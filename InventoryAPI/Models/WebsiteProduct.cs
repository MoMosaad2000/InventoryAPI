using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace InventoryAPI.Models;

[Table("WebsiteProducts")]
public class WebsiteProduct
{
    [Key]
    public int Id { get; set; }

    // PublicId is the only identifier exposed in dashboard/store URLs.
    // The internal numeric Id never appears in a route or API response.
    [Required]
    public Guid PublicId { get; set; } = Guid.NewGuid();

    [Required, MaxLength(100)]
    public string ProductCode { get; set; } = string.Empty;
    public string? ColorCode { get; set; }

    [Required, MaxLength(250)]
    public string Name { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }

    // Manual temporarily; can later be synchronized with warehouse stock.
    public int StockQuantity { get; set; }

    public int SubCategoryId { get; set; }

    [JsonIgnore]
    public SubCategory? SubCategory { get; set; }
    [Column(TypeName = "longtext")]
    public string? Description { get; set; }

    public int PieceCount { get; set; }

    [Column(TypeName = "longtext")]
    public string? Accessories { get; set; }

    [MaxLength(1000)]
    public string? MainImageUrl { get; set; }

    [MaxLength(1000)]
    public string? InstallationCatalogFileUrl { get; set; }

    [MaxLength(1000)]
    public string? InstallationVideoUrl { get; set; }

    [MaxLength(1000)]
    public string? SallaStoreUrl { get; set; }

    [MaxLength(1000)]
    public string? ReviewsContactUrl { get; set; }

    [MaxLength(1000)]
    public string? QrCodeImageUrl { get; set; }

    [Required, MaxLength(1000)]
    public string ProductPageUrl { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;

    public ICollection<WebsiteProductImage> GalleryImages { get; set; } =
        new List<WebsiteProductImage>();

    [Column(TypeName = "decimal(18,2)")]
    public decimal Weights { get; internal set; }
}

[Table("WebsiteProductImages")]
public class WebsiteProductImage
{
    [Key]
    public int Id { get; set; }

    [Required]
    public Guid PublicId { get; set; } = Guid.NewGuid();

    public int WebsiteProductId { get; set; }

    [JsonIgnore]
    public WebsiteProduct? WebsiteProduct { get; set; }

    [Required, MaxLength(1000)]
    public string ImageUrl { get; set; } = string.Empty;

    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class WebsiteProductUpsertRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string ProductCode { get; set; } = string.Empty;

    [Required, StringLength(250, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal Price { get; set; }


    [Range(typeof(decimal), "0", "999999999.99")]
    public decimal Weights { get; set; }

    public string? ColorCode { get; set; }

    [Range(0, int.MaxValue)]
    public int StockQuantity { get; set; }

    [Range(1, int.MaxValue)]
    public int SubCategoryId { get; set; }

    [StringLength(20000)]
    public string? Description { get; set; }

    [Range(0, 1000)]
    public int PieceCount { get; set; }

    [StringLength(20000)]
    public string? Accessories { get; set; }

    [Url, StringLength(1000)]
    public string? InstallationVideoUrl { get; set; }

    [Url, StringLength(1000)]
    public string? SallaStoreUrl { get; set; }

    [Url, StringLength(1000)]
    public string? ReviewsContactUrl { get; set; }

    public IFormFile? MainImage { get; set; }
    public List<IFormFile>? GalleryImages { get; set; }
    public IFormFile? InstallationCatalog { get; set; }

    // Used on update only.
    public bool RemoveMainImage { get; set; }
    public bool RemoveInstallationCatalog { get; set; }
    public List<Guid>? GalleryImagePublicIdsToDelete { get; set; }
}

public class WebsiteProductSummaryDto
{
    public Guid PublicId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string? ColorCode { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal Weights { get; set; }
    public int StockQuantity { get; set; }
    public string? MainImageUrl { get; set; }
    public int SubCategoryId { get; set; }
    public string SubCategoryName { get; set; } = string.Empty;
    public string? QrCodeImageUrl { get; set; }
}

public sealed class WebsiteProductDetailsDto : WebsiteProductSummaryDto
{
    public string? Description { get; set; }
    public int PieceCount { get; set; }
    public string? Accessories { get; set; }
    public IReadOnlyList<WebsiteProductImageDto> GalleryImages { get; set; } =
        Array.Empty<WebsiteProductImageDto>();
    public string? InstallationCatalogFileUrl { get; set; }
    public string? InstallationVideoUrl { get; set; }
    public string? SallaStoreUrl { get; set; }
    public string? ReviewsContactUrl { get; set; }
    public string? QrCodeImageUrl { get; set; }
    public string ProductPageUrl { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class WebsiteProductImageDto
{
    public Guid PublicId { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}

public sealed class WebsiteProductPagedResponse
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
    public IReadOnlyList<WebsiteProductDetailsDto> Items { get; set; } =
        Array.Empty<WebsiteProductDetailsDto>();
}

public sealed class WebsiteProductUploadResponse
{
    public string Url { get; set; } = string.Empty;
}
