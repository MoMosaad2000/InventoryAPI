using InventoryAPI.Data;
using InventoryAPI.Models;
using InventoryAPI.Models.Auth;
using InventoryAPI.Security;
using InventoryAPI.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace InventoryAPI.Controllers;

[ApiController]
[Route("api/website-products")]
public sealed class WebsiteProductsController : ControllerBase
{
    private const string ManagePermission = "website-products:manage";
    private static readonly Regex ProductCodeRegex =
        new("^[A-Za-z0-9][A-Za-z0-9_-]{1,99}$", RegexOptions.Compiled);

    private readonly InventoryDbContext _db;
    private readonly ISecureFileStorageService _storage;
    private readonly IConfiguration _configuration;
    private readonly ILogger<WebsiteProductsController> _logger;

    public WebsiteProductsController(
        InventoryDbContext db,
        ISecureFileStorageService storage,
        IConfiguration configuration,
        ILogger<WebsiteProductsController> logger)
    {
        _db = db;
        _storage = storage;
        _configuration = configuration;
        _logger = logger;
    }

    // ========================= PUBLIC =========================

    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(WebsiteProductPagedResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<WebsiteProductPagedResponse>> GetPublicProducts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] int? subCategoryId = null,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var query = _db.WebsiteProducts
            .AsNoTracking()
            .Where(x => x.IsActive);

        if (subCategoryId.HasValue)
            query = query.Where(x => x.SubCategoryId == subCategoryId.Value);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new WebsiteProductDetailsDto
            {
                PublicId = x.PublicId,
                ProductCode = x.ProductCode,
                Name = x.Name,
                Price = x.Price,
                Weights= x.Weights,
                ColorCode = x.ColorCode,
                StockQuantity = x.StockQuantity,
                MainImageUrl = x.MainImageUrl,
                SubCategoryId = x.SubCategoryId,
                SubCategoryName = _db.SubCategories
                    .Where(sc => sc.Id == x.SubCategoryId)
                    .Select(sc => sc.Name)
                    .FirstOrDefault() ?? string.Empty,
                Description = x.Description,
                PieceCount = x.PieceCount,
                Accessories = x.Accessories,
                GalleryImages = x.GalleryImages
                    .OrderBy(g => g.SortOrder)
                    .Select(g => new WebsiteProductImageDto
                    {
                        PublicId = g.PublicId,
                        ImageUrl = g.ImageUrl,
                        SortOrder = g.SortOrder
                    })
                    .ToList(),
                InstallationCatalogFileUrl = x.InstallationCatalogFileUrl,
                InstallationVideoUrl = x.InstallationVideoUrl,
                SallaStoreUrl = x.SallaStoreUrl,
                ReviewsContactUrl = x.ReviewsContactUrl,
                QrCodeImageUrl = x.QrCodeImageUrl,
                ProductPageUrl = x.ProductPageUrl,
                IsActive = x.IsActive,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        ApplyCurrentPublicLinks(items);

        return Ok(new WebsiteProductPagedResponse
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
            Items = items
        });
    }

    // The storefront URL uses a random Guid, never the internal numeric Id.
    [AllowAnonymous]
    [HttpGet("{publicId:guid}")]
    [ProducesResponseType(typeof(WebsiteProductDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WebsiteProductDetailsDto>> GetPublicProduct(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        var product = await QueryDetails()
            .FirstOrDefaultAsync(x => x.PublicId == publicId && x.IsActive, cancellationToken);

        if (product == null)
            return NotFound(new { success = false, message = "المنتج غير موجود." });

        ApplyCurrentPublicLinks(product);
        return Ok(product);
    }

    [AllowAnonymous]
    [HttpGet("code/{productCode}")]
    public async Task<ActionResult<WebsiteProductDetailsDto>> GetPublicProductByCode(
        string productCode,
        CancellationToken cancellationToken)
    {
        var normalizedCode = NormalizeCode(productCode);
        var product = await QueryDetails()
            .FirstOrDefaultAsync(
                x => x.ProductCode.ToUpper() == normalizedCode.ToUpper() && x.IsActive,
                cancellationToken);

        if (product == null)
            return NotFound(new { success = false, message = "المنتج غير موجود." });

        ApplyCurrentPublicLinks(product);
        return Ok(product);
    }

    [AllowAnonymous]
    [HttpGet("categories")]
    public async Task<ActionResult> GetWebsiteCategories(
        CancellationToken cancellationToken)
    {
        // نحافظ على اسم الرابط القديم حتى لا يتعطل الفرونت،
        // لكن البيانات التي يعيدها هي التصنيفات الفرعية.
        var subCategories = await _db.SubCategories
            .AsNoTracking()
            .Where(sc => _db.WebsiteProducts
                .Any(p => p.SubCategoryId == sc.Id && p.IsActive))
            .OrderBy(sc => sc.Name)
            .Select(sc => new
            {
                sc.Id,
                sc.Name,
                CategoryId = sc.CategoryId
            })
            .ToListAsync(cancellationToken);

        return Ok(subCategories);
    }

    [AllowAnonymous]
    [HttpGet("subcategories")]
    public Task<ActionResult> GetWebsiteSubCategories(
        CancellationToken cancellationToken)
        => GetWebsiteCategories(cancellationToken);

    [AllowAnonymous]
    [HttpGet("{publicId:guid}/qrcode/download")]
    [Produces("image/png")]
    public async Task<IActionResult> DownloadQrCode(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        var product = await _db.WebsiteProducts
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.PublicId == publicId && x.IsActive, cancellationToken);

        if (product == null)
            return NotFound(new { success = false, message = "المنتج غير موجود." });

        var correctProductPageUrl = BuildFrontendProductUrl(product.PublicId);
        var bytes = GenerateQrPng(correctProductPageUrl);
        var safeCode = Regex.Replace(product.ProductCode, "[^A-Za-z0-9_-]", "-");
        return File(bytes, "image/png", $"{safeCode}-QR.png");
    }

    // ========================= ADMIN =========================

    [Authorize]
    [HasPermission(ManagePermission)]
    [HttpGet("/api/admin/website-products")]
    public async Task<ActionResult<WebsiteProductPagedResponse>> GetAdminProducts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool includeInactive = true,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.WebsiteProducts.AsNoTracking().AsQueryable();

        if (!includeInactive)
            query = query.Where(x => x.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim();
            query = query.Where(x => x.Name.Contains(value) || x.ProductCode.Contains(value));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new WebsiteProductDetailsDto
            {
                PublicId = x.PublicId,
                ProductCode = x.ProductCode,
                Name = x.Name,
                ColorCode = x.ColorCode,
                Price = x.Price,
                Weights = x.Weights,
                StockQuantity = x.StockQuantity,
                MainImageUrl = x.MainImageUrl,
                SubCategoryId = x.SubCategoryId,
                SubCategoryName = _db.SubCategories
                    .Where(sc => sc.Id == x.SubCategoryId)
                    .Select(sc => sc.Name)
                    .FirstOrDefault() ?? string.Empty,
                Description = x.Description,
                PieceCount = x.PieceCount,
                Accessories = x.Accessories,
                GalleryImages = x.GalleryImages
                    .OrderBy(g => g.SortOrder)
                    .Select(g => new WebsiteProductImageDto
                    {
                        PublicId = g.PublicId,
                        ImageUrl = g.ImageUrl,
                        SortOrder = g.SortOrder
                    })
                    .ToList(),
                InstallationCatalogFileUrl = x.InstallationCatalogFileUrl,
                InstallationVideoUrl = x.InstallationVideoUrl,
                SallaStoreUrl = x.SallaStoreUrl,
                ReviewsContactUrl = x.ReviewsContactUrl,
                QrCodeImageUrl = x.QrCodeImageUrl,
                ProductPageUrl = x.ProductPageUrl,
                IsActive = x.IsActive,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        ApplyCurrentPublicLinks(items);

        return Ok(new WebsiteProductPagedResponse
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
            Items = items
        });
    }

    [Authorize]
    [HasPermission(ManagePermission)]
    [HttpGet("/api/admin/website-products/{publicId:guid}")]
    public async Task<ActionResult<WebsiteProductDetailsDto>> GetAdminProduct(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        var product = await QueryDetails()
            .FirstOrDefaultAsync(x => x.PublicId == publicId, cancellationToken);

        if (product == null)
            return NotFound(new { success = false, message = "المنتج غير موجود." });

        ApplyCurrentPublicLinks(product);
        return Ok(product);
    }

    [Authorize]
    [HasPermission(ManagePermission)]
    [RequestSizeLimit(50 * 1024 * 1024)]
    [HttpPost("/api/admin/website-products")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<WebsiteProductDetailsDto>> Create(
        [FromForm] WebsiteProductUpsertRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(request, null, cancellationToken);
        if (validationError != null)
            return validationError;

        var now = DateTime.UtcNow;
        var publicId = Guid.NewGuid();
        var productCode = NormalizeCode(request.ProductCode);
        var productPageUrl = BuildFrontendProductUrl(publicId);

        var product = new WebsiteProduct
        {
            PublicId = publicId,
            ProductCode = productCode,
            Name = request.Name.Trim(),
            Price = request.Price,
            Weights =request.Weights,
            ColorCode = CleanOptional(request.ColorCode),
            StockQuantity = request.StockQuantity,
            SubCategoryId = request.SubCategoryId,
            Description = CleanOptional(request.Description),
            PieceCount = request.PieceCount,
            Accessories = CleanOptional(request.Accessories),
            InstallationVideoUrl = CleanUrl(request.InstallationVideoUrl),
            SallaStoreUrl = CleanUrl(request.SallaStoreUrl),
            ReviewsContactUrl = CleanUrl(request.ReviewsContactUrl),
            ProductPageUrl = productPageUrl,
            CreatedAt = now,
            UpdatedAt = now,
            IsActive = true
        };

        if (request.MainImage != null)
            product.MainImageUrl = await SaveImageAsync(
                StorageAreas.WebsiteProductImages, "products", request.MainImage, cancellationToken);

        if (request.InstallationCatalog != null)
            product.InstallationCatalogFileUrl = await SavePdfAsync(
                request.InstallationCatalog, cancellationToken);

        var galleryFiles = request.GalleryImages ?? new List<IFormFile>();
        var sortOrder = 0;
        foreach (var file in galleryFiles)
        {
            product.GalleryImages.Add(new WebsiteProductImage
            {
                PublicId = Guid.NewGuid(),
                ImageUrl = await SaveImageAsync(
                    StorageAreas.WebsiteProductGallery, "galleries", file, cancellationToken),
                SortOrder = sortOrder++,
                CreatedAt = now
            });
        }

        product.QrCodeImageUrl = await SaveQrAsync(product, cancellationToken);

        _db.WebsiteProducts.Add(product);
        AddAudit("WEBSITE_PRODUCT_CREATE", product, null);
        await _db.SaveChangesAsync(cancellationToken);

        var response = await QueryDetails()
            .FirstAsync(x => x.PublicId == product.PublicId, cancellationToken);

        ApplyCurrentPublicLinks(response);

        return CreatedAtAction(nameof(GetAdminProduct), new { publicId = product.PublicId }, response);
    }

    [Authorize]
    [HasPermission(ManagePermission)]
    [RequestSizeLimit(50 * 1024 * 1024)]
    [HttpPut("/api/admin/website-products/{publicId:guid}")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<WebsiteProductDetailsDto>> Update(
        Guid publicId,
        [FromForm] WebsiteProductUpsertRequest request,
        CancellationToken cancellationToken)
    {
        var product = await _db.WebsiteProducts
            .Include(x => x.GalleryImages)
            .FirstOrDefaultAsync(x => x.PublicId == publicId, cancellationToken);

        if (product == null)
            return NotFound(new { success = false, message = "المنتج غير موجود." });

        var validationError = await ValidateRequestAsync(request, product.Id, cancellationToken);
        if (validationError != null)
            return validationError;

        var oldValues =
            $"Code={product.ProductCode};Name={product.Name};Price={product.Price};Qty={product.StockQuantity}";

        product.ProductCode = NormalizeCode(request.ProductCode);
        product.Name = request.Name.Trim();
        product.Price = request.Price;
        product.Weights= request.Weights;
        product.ColorCode = CleanOptional(request.ColorCode);
        product.StockQuantity = request.StockQuantity;
        product.SubCategoryId = request.SubCategoryId;
        product.Description = CleanOptional(request.Description);
        product.PieceCount = request.PieceCount;
        product.Accessories = CleanOptional(request.Accessories);
        product.InstallationVideoUrl = CleanUrl(request.InstallationVideoUrl);
        product.SallaStoreUrl = CleanUrl(request.SallaStoreUrl);
        product.ReviewsContactUrl = CleanUrl(request.ReviewsContactUrl);
        product.UpdatedAt = DateTime.UtcNow;

        if (request.RemoveMainImage && !string.IsNullOrWhiteSpace(product.MainImageUrl))
        {
            await _storage.ArchiveAsync(
                StorageAreas.WebsiteProductImages, product.MainImageUrl, cancellationToken);
            product.MainImageUrl = null;
        }

        if (request.MainImage != null)
        {
            if (!string.IsNullOrWhiteSpace(product.MainImageUrl))
                await _storage.ArchiveAsync(
                    StorageAreas.WebsiteProductImages, product.MainImageUrl, cancellationToken);

            product.MainImageUrl = await SaveImageAsync(
                StorageAreas.WebsiteProductImages, "products", request.MainImage, cancellationToken);
        }

        if (request.RemoveInstallationCatalog &&
            !string.IsNullOrWhiteSpace(product.InstallationCatalogFileUrl))
        {
            await _storage.ArchiveAsync(
                StorageAreas.WebsiteProductCatalogs,
                product.InstallationCatalogFileUrl,
                cancellationToken);
            product.InstallationCatalogFileUrl = null;
        }

        if (request.InstallationCatalog != null)
        {
            if (!string.IsNullOrWhiteSpace(product.InstallationCatalogFileUrl))
                await _storage.ArchiveAsync(
                    StorageAreas.WebsiteProductCatalogs,
                    product.InstallationCatalogFileUrl,
                    cancellationToken);

            product.InstallationCatalogFileUrl =
                await SavePdfAsync(request.InstallationCatalog, cancellationToken);
        }

        var galleryIdsToDelete = request.GalleryImagePublicIdsToDelete?
            .ToHashSet() ?? new HashSet<Guid>();

        foreach (var image in product.GalleryImages
                     .Where(x => galleryIdsToDelete.Contains(x.PublicId))
                     .ToList())
        {
            await _storage.ArchiveAsync(
                StorageAreas.WebsiteProductGallery, image.ImageUrl, cancellationToken);
            _db.WebsiteProductImages.Remove(image);
        }

        var nextSortOrder = product.GalleryImages
            .Where(x => !galleryIdsToDelete.Contains(x.PublicId))
            .Select(x => x.SortOrder)
            .DefaultIfEmpty(-1)
            .Max() + 1;

        foreach (var file in request.GalleryImages ?? new List<IFormFile>())
        {
            product.GalleryImages.Add(new WebsiteProductImage
            {
                PublicId = Guid.NewGuid(),
                ImageUrl = await SaveImageAsync(
                    StorageAreas.WebsiteProductGallery, "galleries", file, cancellationToken),
                SortOrder = nextSortOrder++,
                CreatedAt = DateTime.UtcNow
            });
        }

        AddAudit("WEBSITE_PRODUCT_UPDATE", product, oldValues);
        await _db.SaveChangesAsync(cancellationToken);

        var response = await QueryDetails()
            .FirstAsync(x => x.PublicId == publicId, cancellationToken);

        ApplyCurrentPublicLinks(response);

        return Ok(response);
    }

    [Authorize]
    [HasPermission(ManagePermission)]
    [HttpDelete("/api/admin/website-products/{publicId:guid}")]
    public async Task<IActionResult> SoftDelete(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        var product = await _db.WebsiteProducts
            .FirstOrDefaultAsync(x => x.PublicId == publicId, cancellationToken);

        if (product == null)
            return NotFound(new { success = false, message = "المنتج غير موجود." });

        product.IsActive = false;
        product.UpdatedAt = DateTime.UtcNow;
        AddAudit("WEBSITE_PRODUCT_SOFT_DELETE", product, null);
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new { success = true, message = "تم إيقاف المنتج بنجاح." });
    }

    [Authorize]
    [HasPermission(ManagePermission)]
    [HttpPatch("/api/admin/website-products/{publicId:guid}/restore")]
    public async Task<IActionResult> Restore(
        Guid publicId,
        CancellationToken cancellationToken)
    {
        var product = await _db.WebsiteProducts
            .FirstOrDefaultAsync(x => x.PublicId == publicId, cancellationToken);

        if (product == null)
            return NotFound(new { success = false, message = "المنتج غير موجود." });

        product.IsActive = true;
        product.UpdatedAt = DateTime.UtcNow;
        AddAudit("WEBSITE_PRODUCT_RESTORE", product, null);
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new { success = true, message = "تم تفعيل المنتج بنجاح." });
    }

    [Authorize]
    [HasPermission(ManagePermission)]
    [RequestSizeLimit(15 * 1024 * 1024)]
    [HttpPost("/api/admin/website-products/upload/image")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<WebsiteProductUploadResponse>> UploadImage(
        [FromForm] WebsiteProductSingleFileUploadRequest request,
        CancellationToken cancellationToken)
    {
        if (request.File == null || request.File.Length == 0)
            return BadRequest(new { success = false, message = "اختر صورة صالحة." });

        var url = await SaveImageAsync(
            StorageAreas.WebsiteProductImages, "products", request.File, cancellationToken);

        return Ok(new WebsiteProductUploadResponse { Url = url });
    }

    [Authorize]
    [HasPermission(ManagePermission)]
    [RequestSizeLimit(25 * 1024 * 1024)]
    [HttpPost("/api/admin/website-products/upload/pdf")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<WebsiteProductUploadResponse>> UploadPdf(
        [FromForm] WebsiteProductSingleFileUploadRequest request,
        CancellationToken cancellationToken)
    {
        if (request.File == null || request.File.Length == 0)
            return BadRequest(new { success = false, message = "اختر ملف PDF صالحًا." });

        var url = await SavePdfAsync(request.File, cancellationToken);
        return Ok(new WebsiteProductUploadResponse { Url = url });
    }


    /// <summary>
    /// Repairs ProductPageUrl and QR images for products created before the
    /// HashRouter product route was introduced.
    /// Run this endpoint once after publishing the corrected controller.
    /// </summary>
    [Authorize]
    [HasPermission(ManagePermission)]
    [HttpPost("/api/admin/website-products/repair-product-links-and-qrcodes")]
    public async Task<IActionResult> RepairProductLinksAndQrCodes(
        CancellationToken cancellationToken)
    {
        var products = await _db.WebsiteProducts
            .ToListAsync(cancellationToken);

        var updatedCount = 0;

        foreach (var product in products)
        {
            var correctProductPageUrl = BuildFrontendProductUrl(product.PublicId);

            if (!string.Equals(
                    product.ProductPageUrl,
                    correctProductPageUrl,
                    StringComparison.Ordinal))
            {
                product.ProductPageUrl = correctProductPageUrl;
            }

            // Recreate the physical QR image using the corrected public URL.
            product.QrCodeImageUrl = await SaveQrAsync(product, cancellationToken);
            product.UpdatedAt = DateTime.UtcNow;
            updatedCount++;
        }

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new
        {
            success = true,
            message = "Product links and QR codes were repaired successfully.",
            updatedCount,
            routeFormat = "https://arikafarah.com.sa/#/specification/{publicId}"
        });
    }

    // ========================= HELPERS =========================

    private IQueryable<WebsiteProductDetailsDto> QueryDetails()
    {
        return _db.WebsiteProducts
            .AsNoTracking()
            .Select(x => new WebsiteProductDetailsDto
            {
                PublicId = x.PublicId,
                ProductCode = x.ProductCode,
                Name = x.Name,
                ColorCode = x.ColorCode,
                Price = x.Price,
                Weights=x.Weights,
                StockQuantity = x.StockQuantity,
                MainImageUrl = x.MainImageUrl,
                SubCategoryId = x.SubCategoryId,
                SubCategoryName = _db.SubCategories
                    .Where(sc => sc.Id == x.SubCategoryId)
                    .Select(sc => sc.Name)
                    .FirstOrDefault() ?? string.Empty,
                Description = x.Description,
                PieceCount = x.PieceCount,
                Accessories = x.Accessories,
                GalleryImages = x.GalleryImages
                    .OrderBy(g => g.SortOrder)
                    .Select(g => new WebsiteProductImageDto
                    {
                        PublicId = g.PublicId,
                        ImageUrl = g.ImageUrl,
                        SortOrder = g.SortOrder
                    })
                    .ToList(),
                InstallationCatalogFileUrl = x.InstallationCatalogFileUrl,
                InstallationVideoUrl = x.InstallationVideoUrl,
                SallaStoreUrl = x.SallaStoreUrl,
                ReviewsContactUrl = x.ReviewsContactUrl,
                QrCodeImageUrl = x.QrCodeImageUrl,
                ProductPageUrl = x.ProductPageUrl,
                IsActive = x.IsActive,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt
            });
    }

    private async Task<ActionResult?> ValidateRequestAsync(
        WebsiteProductUpsertRequest request,
        int? currentProductId,
        CancellationToken cancellationToken)
    {
        var code = NormalizeCode(request.ProductCode);

        if (!ProductCodeRegex.IsMatch(code))
        {
            return BadRequest(new
            {
                success = false,
                message = "كود المنتج يسمح فقط بالحروف الإنجليزية والأرقام والشرطة والشرطة السفلية."
            });
        }

        if (!await _db.SubCategories.AnyAsync(x => x.Id == request.SubCategoryId, cancellationToken))
            return BadRequest(new { success = false, message = "التصنيف الفرعي غير موجود." });

        var duplicate = await _db.WebsiteProducts.AnyAsync(
            x => x.ProductCode == code &&
                 (!currentProductId.HasValue || x.Id != currentProductId.Value),
            cancellationToken);

        if (duplicate)
            return Conflict(new { success = false, message = "كود المنتج مستخدم بالفعل." });

        if ((request.GalleryImages?.Count ?? 0) > 20)
            return BadRequest(new { success = false, message = "الحد الأقصى 20 صورة للمعرض." });

        return null;
    }

    private async Task<string> SaveImageAsync(
        string area,
        string urlFolder,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not ".jpg" and not ".jpeg" and not ".png" and not ".webp")
            throw new InvalidOperationException("يسمح فقط بصور JPG أو PNG أو WEBP.");

        var stored = await _storage.SaveAsync(area, file, cancellationToken);
        if (!stored.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ||
            stored.ContentType is "image/gif" or "image/bmp")
            throw new InvalidOperationException("نوع الصورة غير مسموح.");

        return BuildStorageUrl(urlFolder, stored.FileName);
    }

    private async Task<string> SavePdfAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("يسمح فقط بملفات PDF.");

        var stored = await _storage.SaveAsync(
            StorageAreas.WebsiteProductCatalogs, file, cancellationToken);

        if (!string.Equals(stored.ContentType, "application/pdf", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("محتوى الملف ليس PDF صالحًا.");

        return BuildStorageUrl("catalogs", stored.FileName);
    }

    private async Task<string> SaveQrAsync(
        WebsiteProduct product,
        CancellationToken cancellationToken)
    {
        var qrRoot = _configuration["Uploads:WebsiteProductQrCodesPath"]
            ?? Path.Combine(
                _configuration["Uploads:WebsiteProductsPath"]
                    ?? @"D:\MMusadFolder\AreekaFarahData\Uploads\imgWebsite",
                "qrcodes");

        Directory.CreateDirectory(qrRoot);

        product.ProductPageUrl = BuildFrontendProductUrl(product.PublicId);

        var version = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
        var fileName = $"{product.PublicId:N}-{version}.png";
        var fullPath = Path.Combine(qrRoot, fileName);
        var bytes = GenerateQrPng(product.ProductPageUrl);

        await System.IO.File.WriteAllBytesAsync(
            fullPath,
            bytes,
            cancellationToken);

        return BuildStorageUrl("qrcodes", fileName);
    }

    private static byte[] GenerateQrPng(string value)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(value, QRCodeGenerator.ECCLevel.Q);
        var qr = new PngByteQRCode(data);
        // Usually produces well above 300x300 pixels, suitable for print.
        return qr.GetGraphic(20);
    }

    private static string BuildFrontendProductUrl(Guid publicId)
    {
        return $"https://arikafarah.com.sa/#/specification/{publicId:D}";
    }

    private static void ApplyCurrentPublicLinks(WebsiteProductDetailsDto product)
    {
        product.ProductPageUrl = BuildFrontendProductUrl(product.PublicId);

        // Always return a live QR endpoint instead of an old stored PNG path.
        // The version query prevents browser and phone cache from showing an old QR.
        product.QrCodeImageUrl =
            $"/api/website-products/{product.PublicId:D}/qrcode/download?v={product.UpdatedAt.Ticks}";
    }

    private static void ApplyCurrentPublicLinks(IEnumerable<WebsiteProductDetailsDto> products)
    {
        foreach (var product in products)
            ApplyCurrentPublicLinks(product);
    }

    private string BuildStorageUrl(string folder, string fileName)
    {
        var requestPath = (_configuration["WebsiteProducts:StorageRequestPath"]
            ?? "/website-uploads").TrimEnd('/');

        return $"{requestPath}/{folder}/{Uri.EscapeDataString(fileName)}";
    }

    private static string NormalizeCode(string? value) =>
        (value ?? string.Empty).Trim().ToUpperInvariant();

    private static string? CleanOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? CleanUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            throw new InvalidOperationException("الرابط غير صالح.");

        return uri.ToString();
    }

    private void AddAudit(string action, WebsiteProduct product, string? oldValues)
    {
        int? userId = null;
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(claim, out var parsed))
            userId = parsed;

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityName = nameof(WebsiteProduct),
            EntityId = product.Id > 0 ? product.Id : null,
            OldValues = oldValues,
            NewValues =
                $"PublicId={product.PublicId};Code={product.ProductCode};Name={product.Name};Price={product.Price};Qty={product.StockQuantity}",
            IpAddress = Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim()
                        ?? HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Request.Headers.UserAgent.ToString(),
            Timestamp = DateTime.UtcNow
        });
    }
}


/// <summary>
/// Multipart request used by the standalone image/PDF upload endpoints.
/// Kept in this controller file so replacing the controller is sufficient.
/// </summary>
public sealed class WebsiteProductSingleFileUploadRequest
{
    [Required]
    public IFormFile? File { get; set; }
}