using InventoryAPI.Data;
using InventoryAPI.Models;
using InventoryAPI.Services.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace InventoryAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class FinalProductController : ControllerBase
    {
        private readonly InventoryDbContext _context;
        private readonly ISecureFileStorageService _fileStorage;

        public FinalProductController(
            InventoryDbContext context,
            ISecureFileStorageService fileStorage)
        {
            _context = context;
            _fileStorage = fileStorage;
        }

        private void DisableResponseCaching()
        {
            Response.Headers["Cache-Control"] = "no-store, no-cache, must-revalidate, max-age=0";
            Response.Headers["Pragma"] = "no-cache";
            Response.Headers["Expires"] = "0";
        }

        private string? NormalizeImageUrl(string? imagePath)
        {
            var fileName = _fileStorage.ExtractFileName(imagePath);
            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            return $"{Request.Scheme}://{Request.Host}/api/FinalProduct/image/{Uri.EscapeDataString(fileName)}";
        }

        private async Task<string?> SaveProductFileAsync(
            IFormFile? file,
            CancellationToken cancellationToken = default)
        {
            if (file == null || file.Length == 0)
                return null;

            var saved = await _fileStorage.SaveAsync(
                StorageAreas.FinalProducts,
                file,
                cancellationToken);

            // Keep a relative storage key in DB, never a physical Windows path.
            return saved.StorageKey;
        }

        private async Task<(string MainName, string SubName)> ResolveCategoryNamesAsync(
            FinalProductCreateDTO dto)
        {
            var mainCategoryName = dto.MainCategoryName ?? "";
            var subCategoryName = dto.SubCategoryName ?? "";

            if (dto.MainCategoryId > 0)
            {
                mainCategoryName = await _context.Categories
                    .Where(c => c.Id == dto.MainCategoryId)
                    .Select(c => c.Name)
                    .FirstOrDefaultAsync() ?? mainCategoryName;
            }

            if (dto.SubCategoryId > 0)
            {
                subCategoryName = await _context.SubCategories
                    .Where(s => s.Id == dto.SubCategoryId)
                    .Select(s => s.Name)
                    .FirstOrDefaultAsync() ?? subCategoryName;
            }

            return (mainCategoryName.Trim(), subCategoryName.Trim());
        }

        private static List<FinalProductComponent> ParseComponents(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new List<FinalProductComponent>();

            var values = JsonSerializer.Deserialize<List<FinalProductComponentDTO>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new List<FinalProductComponentDTO>();

            return values
                .Where(c => c.RawMaterialId > 0 && c.Quantity > 0)
                .Select(c => new FinalProductComponent
                {
                    RawMaterialId = c.RawMaterialId,
                    Name = c.Name?.Trim() ?? "",
                    Code = c.Code?.Trim() ?? "",
                    UnitId = c.UnitId,
                    Quantity = c.Quantity,
                    Price = c.Price < 0 ? 0 : c.Price
                })
                .ToList();
        }

        private static List<IndirectCost> ParseIndirectCosts(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new List<IndirectCost>();

            var values = JsonSerializer.Deserialize<List<IndirectCostDTO>>(
                json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? new List<IndirectCostDTO>();

            return values
                .Where(i => !string.IsNullOrWhiteSpace(i.AccountCode))
                .Select(i => new IndirectCost
                {
                    AccountCode = i.AccountCode.Trim(),
                    AccountName = i.AccountName?.Trim() ?? "",
                    AllocationBasis = i.AllocationBasis?.Trim() ?? "",
                    UnitCost = i.UnitCost < 0 ? 0 : i.UnitCost,
                    MainClassification = i.MainClassification?.Trim() ?? ""
                })
                .ToList();
        }

        [HttpPost]
        public async Task<IActionResult> CreateFinalProduct([FromForm] FinalProductCreateDTO dto)
        {
            try
            {
                dto.Name = (dto.Name ?? "").Trim();
                dto.Code = (dto.Code ?? "").Trim();

                if (string.IsNullOrWhiteSpace(dto.Name))
                    return BadRequest(new { message = "اسم المنتج مطلوب" });

                if (string.IsNullOrWhiteSpace(dto.Code))
                    return BadRequest(new { message = "كود المنتج مطلوب" });

                if (await _context.FinalProducts.AsNoTracking().AnyAsync(x => x.Code == dto.Code))
                    return Conflict(new { message = "يوجد منتج تام بنفس الكود." });

                var fileError = ValidateProductFile(dto.ImageFile);
                if (fileError != null)
                    return BadRequest(new { message = fileError });

                var categoryNames = await ResolveCategoryNamesAsync(dto);
                var components = ParseComponents(dto.Components);

                if (components.Count == 0)
                    return BadRequest(new { message = "يجب إضافة خامة واحدة على الأقل." });

                var product = new FinalProduct
                {
                    Name = dto.Name,
                    Code = dto.Code,
                    MainCategoryId = dto.MainCategoryId,
                    SubCategoryId = dto.SubCategoryId,
                    MainCategoryName = categoryNames.MainName,
                    SubCategoryName = categoryNames.SubName,
                    Unit = (dto.Unit ?? "").Trim(),
                    WarehouseId = dto.WarehouseId,
                    Description = dto.Description?.Trim() ?? "",
                    ProductionDurationHours = Math.Max(dto.ProductionDurationHours, 0),
                    InitialPrice = dto.InitialPrice < 0 ? 0m : dto.InitialPrice,
                    ColorCode = dto.ColorCode?.Trim() ?? "",
                    Components = components,
                    IndirectCosts = ParseIndirectCosts(dto.IndirectCosts)
                };

                product.ImagePath = await SaveProductFileAsync(dto.ImageFile, HttpContext.RequestAborted);

                _context.FinalProducts.Add(product);
                await _context.SaveChangesAsync();

                product.ImagePath = NormalizeImageUrl(product.ImagePath);
                return Ok(product);
            }
            catch (JsonException)
            {
                return BadRequest(new { message = "بيانات الخامات أو التكاليف غير المباشرة غير صحيحة." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "خطأ في السيرفر", details = ex.Message });
            }

        }
        private static string? ValidateProductFile(IFormFile? file)
        {
            if (file == null)
                return null;

            const long maxSize = 15 * 1024 * 1024;

            if (file.Length == 0)
                return "الملف فارغ.";

            if (file.Length > maxSize)
                return "حجم الملف أكبر من 15MB.";

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();

            string[] allowed =
            {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp",
        ".pdf"
    };

            if (!allowed.Contains(ext))
                return "نوع الملف غير مدعوم.";

            return null;
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateFinalProduct(
            int id,
            [FromForm] FinalProductCreateDTO dto,
            CancellationToken cancellationToken)
        {
            try
            {
                var product = await _context.FinalProducts
                    .Include(x => x.Components)
                    .Include(x => x.IndirectCosts)
                    .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

                if (product == null)
                    return NotFound(new { message = "المنتج التام غير موجود." });

                dto.Name = (dto.Name ?? "").Trim();
                dto.Code = (dto.Code ?? "").Trim();

                if (string.IsNullOrWhiteSpace(dto.Name))
                    return BadRequest(new { message = "اسم المنتج مطلوب" });

                if (string.IsNullOrWhiteSpace(dto.Code))
                    return BadRequest(new { message = "كود المنتج مطلوب" });

                if (await _context.FinalProducts
                    .AsNoTracking()
                    .AnyAsync(x => x.Id != id && x.Code == dto.Code))
                    return Conflict(new { message = "يوجد منتج تام آخر بنفس الكود." });

                var fileError = ValidateProductFile(dto.ImageFile);
                if (fileError != null)
                    return BadRequest(new { message = fileError });

                var components = ParseComponents(dto.Components);
                if (components.Count == 0)
                    return BadRequest(new { message = "يجب إضافة خامة واحدة على الأقل." });

                var categoryNames = await ResolveCategoryNamesAsync(dto);
                var newImagePath = await SaveProductFileAsync(dto.ImageFile, HttpContext.RequestAborted);

                product.Name = dto.Name;
                product.Code = dto.Code;
                product.MainCategoryId = dto.MainCategoryId;
                product.SubCategoryId = dto.SubCategoryId;
                product.MainCategoryName = categoryNames.MainName;
                product.SubCategoryName = categoryNames.SubName;
                product.Unit = (dto.Unit ?? "").Trim();
                product.WarehouseId = dto.WarehouseId;
                product.Description = dto.Description?.Trim() ?? "";
                product.ProductionDurationHours = Math.Max(dto.ProductionDurationHours, 0);
                product.InitialPrice = dto.InitialPrice < 0 ? 0m : dto.InitialPrice;

                // لو لم يرفع المستخدم ملفًا جديدًا نحتفظ بالملف القديم.
                if (!string.IsNullOrWhiteSpace(newImagePath))
                    product.ImagePath = newImagePath;

                _context.FinalProductComponents.RemoveRange(product.Components);
                _context.IndirectCosts.RemoveRange(product.IndirectCosts);
                product.ColorCode = dto.ColorCode?.Trim() ?? "";
                product.Components = components;
                product.IndirectCosts = ParseIndirectCosts(dto.IndirectCosts);

                // نعلّم خصائص المنتج الأساسية صراحةً كمعدلة، خصوصًا الاسم،
                // حتى يتم إرسال UPDATE فعلي لقاعدة البيانات مهما كانت حالة التتبع.
                _context.Entry(product).Property(x => x.Name).IsModified = true;
                _context.Entry(product).Property(x => x.Code).IsModified = true;
                _context.Entry(product).Property(x => x.Unit).IsModified = true;
                _context.Entry(product).Property(x => x.Description).IsModified = true;
                _context.Entry(product).Property(x => x.ColorCode).IsModified = true;
                _context.Entry(product).Property(x => x.MainCategoryId).IsModified = true;
                _context.Entry(product).Property(x => x.SubCategoryId).IsModified = true;
                _context.Entry(product).Property(x => x.MainCategoryName).IsModified = true;
                _context.Entry(product).Property(x => x.SubCategoryName).IsModified = true;
                _context.Entry(product).Property(x => x.WarehouseId).IsModified = true;
                _context.Entry(product).Property(x => x.ProductionDurationHours).IsModified = true;
                _context.Entry(product).Property(x => x.InitialPrice).IsModified = true;

                await _context.SaveChangesAsync(cancellationToken);

                // امسح أي نسخة متتبعة واقرأ المنتج من قاعدة البيانات من جديد،
                // عشان الاستجابة ترجع الاسم الجديد المؤكد وليس قيمة قديمة من الذاكرة.
                _context.ChangeTracker.Clear();

                var updatedProduct = await _context.FinalProducts
                    .AsNoTracking()
                    .Include(x => x.Components)
                    .Include(x => x.IndirectCosts)
                    .FirstAsync(x => x.Id == id, cancellationToken);

                updatedProduct.ImagePath = NormalizeImageUrl(updatedProduct.ImagePath);
                DisableResponseCaching();

                return Ok(new
                {
                    success = true,
                    message = "تم تحديث المنتج والاسم بنجاح.",
                    data = updatedProduct
                });
            }
            catch (JsonException)
            {
                return BadRequest(new { message = "بيانات الخامات أو التكاليف غير المباشرة غير صحيحة." });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "خطأ في تحديث المنتج", details = ex.Message });
            }
        }

        [HttpGet]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<ActionResult<IEnumerable<FinalProduct>>> GetAll()
        {
            DisableResponseCaching();
            var products = await _context.FinalProducts
                .Include(p => p.Components)
                .Include(p => p.IndirectCosts)
                .ToListAsync();

            foreach (var product in products)
            {
                product.ImagePath = NormalizeImageUrl(product.ImagePath);
            }

            return Ok(products);
        }

        [HttpGet("lookup")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetLookup()
        {
            DisableResponseCaching();
            var request = HttpContext.Request;
            var baseUrl = $"{request.Scheme}://{request.Host}";

            var rows = await _context.FinalProducts
                .AsNoTracking()
                .OrderBy(x => x.Code)
                .Select(x => new
                {
                    x.Id,
                    x.Code,
                    x.Name,
                    x.Unit,
                    x.InitialPrice,
                    x.ColorCode,
                    x.ImagePath
                })
                .ToListAsync();

            var products = rows.Select(x => new
            {
                x.Id,
                x.Code,
                x.Name,
                x.Unit,
                x.InitialPrice,
                x.ColorCode,
                ImagePath = string.IsNullOrWhiteSpace(x.ImagePath)
                    ? null
                    : $"{baseUrl}/api/FinalProduct/image/{Uri.EscapeDataString(Path.GetFileName(x.ImagePath))}"
            });

            return Ok(products);
        }

        [HttpGet("name-map")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> GetCurrentNameMap()
        {
            DisableResponseCaching();

            var finalProducts = await _context.FinalProducts
                .AsNoTracking()
                .Select(x => new FinalProduct
                {
                    Id = x.Id,
                    Code = x.Code,
                    Name = x.Name,
                    ColorCode = x.ColorCode
                })
                .ToListAsync();

            return Ok(ProductNameResolver.BuildNameMap(finalProducts));
        }

        [HttpGet("{id}")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<ActionResult<FinalProduct>> GetById(int id)
        {
            DisableResponseCaching();
            var product = await _context.FinalProducts
                .Include(p => p.Components)
                .Include(p => p.IndirectCosts)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
                return NotFound();

            product.ImagePath = NormalizeImageUrl(product.ImagePath);
            return Ok(product);
        }

        [AllowAnonymous]
        [HttpGet("image/{fileName}")]
        [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
        public IActionResult GetImage(string fileName)
        {
            var safeFileName = _fileStorage.ExtractFileName(fileName);
            if (string.IsNullOrWhiteSpace(safeFileName))
                return BadRequest();

            var filePath = _fileStorage.ResolvePhysicalPath(
                StorageAreas.FinalProducts,
                safeFileName,
                "Uploads",
                "uploads",
                "wwwroot/Uploads",
                "wwwroot/uploads");

            if (string.IsNullOrWhiteSpace(filePath))
                return NotFound(new
                {
                    message = "ملف المنتج غير موجود على السيرفر.",
                    fileName = safeFileName
                });

            Response.Headers["X-Content-Type-Options"] = "nosniff";

            var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite);

            return File(
                stream,
                _fileStorage.GetContentType(safeFileName),
                enableRangeProcessing: true);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var product = await _context.FinalProducts
                .Include(p => p.Components)
                .Include(p => p.IndirectCosts)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
                return NotFound();

            _context.FinalProductComponents.RemoveRange(product.Components);
            _context.IndirectCosts.RemoveRange(product.IndirectCosts);
            _context.FinalProducts.Remove(product);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}