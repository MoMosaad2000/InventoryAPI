using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace InventoryAPI.Services.Security;

public static class StorageAreas
{
    public const string FinalProducts = "FinalProducts";
    public const string Quotations = "Quotations";
    public const string PurchaseInvoices = "PurchaseInvoices";
    public const string WebsiteProductImages = "WebsiteProductImages";
    public const string WebsiteProductGallery = "WebsiteProductGallery";
    public const string WebsiteProductCatalogs = "WebsiteProductCatalogs";
}

public sealed record StoredFileResult(
    string FileName,
    string StorageKey,
    string PhysicalPath,
    string ContentType,
    long Length);

public interface ISecureFileStorageService
{
    Task<StoredFileResult> SaveAsync(
        string area,
        IFormFile file,
        CancellationToken cancellationToken = default);

    string? ResolvePhysicalPath(
        string area,
        string? storageKeyOrFileName,
        params string[] legacyRelativeFolders);

    bool Exists(
        string area,
        string? storageKeyOrFileName,
        params string[] legacyRelativeFolders);

    string GetContentType(string fileName);

    string ExtractFileName(string? storageKeyOrUrl);

    Task ArchiveAsync(
        string area,
        string? storageKeyOrFileName,
        CancellationToken cancellationToken = default);
}

public sealed class SecureFileStorageService : ISecureFileStorageService
{
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    private static readonly IReadOnlyDictionary<string, string> MimeToExtension =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image/jpeg"] = ".jpg",
            ["image/png"] = ".png",
            ["image/webp"] = ".webp",
            ["image/gif"] = ".gif",
            ["image/bmp"] = ".bmp",
            ["application/pdf"] = ".pdf"
        };

    public SecureFileStorageService(
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    public async Task<StoredFileResult> SaveAsync(
        string area,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        var normalizedArea = NormalizeArea(area);
        var maxBytes =
            _configuration.GetValue<long?>("Uploads:MaxBytes")
            ?? 15L * 1024L * 1024L;

        if (file.Length <= 0)
            throw new InvalidOperationException("الملف فارغ.");

        if (file.Length > maxBytes)
            throw new InvalidOperationException(
                $"حجم الملف يتجاوز الحد المسموح ({maxBytes / 1024 / 1024} MB).");

        var detectedMime = await DetectMimeAsync(file, cancellationToken);
        if (!MimeToExtension.TryGetValue(detectedMime, out var extension))
            throw new InvalidOperationException("نوع الملف غير مدعوم.");

        var directory = GetAreaDirectory(normalizedArea);
        Directory.CreateDirectory(directory);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var physicalPath = Path.Combine(directory, fileName);

        await using (var target = new FileStream(
            physicalPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true))
        {
            await file.CopyToAsync(target, cancellationToken);
            await target.FlushAsync(cancellationToken);
        }

        return new StoredFileResult(
            FileName: fileName,
            StorageKey: $"{normalizedArea}/{fileName}",
            PhysicalPath: physicalPath,
            ContentType: detectedMime,
            Length: file.Length);
    }

    public string? ResolvePhysicalPath(
        string area,
        string? storageKeyOrFileName,
        params string[] legacyRelativeFolders)
    {
        var fileName = ExtractFileName(storageKeyOrFileName);
        if (string.IsNullOrWhiteSpace(fileName))
            return null;

        var normalizedArea = NormalizeArea(area);
        var candidates = new List<string>
        {
            Path.Combine(GetAreaDirectory(normalizedArea), fileName)
        };

        var webRoot = _environment.WebRootPath
            ?? Path.Combine(_environment.ContentRootPath, "wwwroot");

        foreach (var legacyFolder in legacyRelativeFolders ?? Array.Empty<string>())
        {
            var safeParts = legacyFolder
                .Replace('\\', '/')
                .Split('/', StringSplitOptions.RemoveEmptyEntries);

            candidates.Add(Path.Combine(
                new[] { webRoot }.Concat(safeParts).Append(fileName).ToArray()));
            candidates.Add(Path.Combine(
                new[] { _environment.ContentRootPath }
                    .Concat(safeParts)
                    .Append(fileName)
                    .ToArray()));
            candidates.Add(Path.Combine(
                new[] { AppContext.BaseDirectory }
                    .Concat(safeParts)
                    .Append(fileName)
                    .ToArray()));
        }

        // Common legacy locations used by previous versions.
        candidates.Add(Path.Combine(webRoot, "Uploads", fileName));
        candidates.Add(Path.Combine(webRoot, "uploads", fileName));
        candidates.Add(Path.Combine(webRoot, "uploads", "quotations", fileName));
        candidates.Add(Path.Combine(_environment.ContentRootPath, "Uploads", fileName));
        candidates.Add(Path.Combine(_environment.ContentRootPath, "uploads", fileName));

        return candidates
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(File.Exists);
    }

    public bool Exists(
        string area,
        string? storageKeyOrFileName,
        params string[] legacyRelativeFolders)
    {
        var path = ResolvePhysicalPath(
            area,
            storageKeyOrFileName,
            legacyRelativeFolders);

        return !string.IsNullOrWhiteSpace(path) && File.Exists(path);
    }

    public string GetContentType(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };
    }

    public string ExtractFileName(string? storageKeyOrUrl)
    {
        if (string.IsNullOrWhiteSpace(storageKeyOrUrl))
            return string.Empty;

        var value = storageKeyOrUrl.Trim().Replace('\\', '/');

        if (Uri.TryCreate(value, UriKind.Absolute, out var absoluteUri))
            value = absoluteUri.LocalPath;

        var fileName = Path.GetFileName(value);
        return IsSafeFileName(fileName) ? fileName : string.Empty;
    }

    public Task ArchiveAsync(
        string area,
        string? storageKeyOrFileName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var physicalPath = ResolvePhysicalPath(area, storageKeyOrFileName);
        if (string.IsNullOrWhiteSpace(physicalPath) || !File.Exists(physicalPath))
            return Task.CompletedTask;

        var normalizedArea = NormalizeArea(area);
        var archiveDirectory = Path.Combine(
            GetStorageRoot(),
            "_Archive",
            normalizedArea,
            DateTime.UtcNow.ToString("yyyy-MM"));

        Directory.CreateDirectory(archiveDirectory);

        var archivedName =
            $"{DateTime.UtcNow:yyyyMMddHHmmssfff}_{Path.GetFileName(physicalPath)}";
        var archivedPath = Path.Combine(archiveDirectory, archivedName);

        File.Move(physicalPath, archivedPath, overwrite: false);
        return Task.CompletedTask;
    }

    private string GetAreaDirectory(string normalizedArea)
    {
        var configuredSpecific = _configuration[$"Uploads:{normalizedArea}Path"];
        if (!string.IsNullOrWhiteSpace(configuredSpecific))
            return Path.GetFullPath(configuredSpecific);

        return Path.Combine(GetStorageRoot(), normalizedArea);
    }

    private string GetStorageRoot()
    {
        var configuredRoot = _configuration["Uploads:RootPath"];
        if (!string.IsNullOrWhiteSpace(configuredRoot))
            return Path.GetFullPath(configuredRoot);

        var legacyStoragePath = _configuration["Uploads:StoragePath"];
        if (!string.IsNullOrWhiteSpace(legacyStoragePath))
        {
            return Path.IsPathRooted(legacyStoragePath)
                ? Path.GetFullPath(legacyStoragePath)
                : Path.GetFullPath(
                    Path.Combine(_environment.ContentRootPath, legacyStoragePath));
        }

        // Production fallback: persistent folder outside the publish directory.
        // Publishing or replacing the API files will never delete uploaded files.
        return Path.GetFullPath(@"D:\MMusadFolder\AreekaFarahData\Uploads");
    }

    private static string NormalizeArea(string area)
    {
        var value = (area ?? string.Empty).Trim();

        return value switch
        {
            StorageAreas.FinalProducts => StorageAreas.FinalProducts,
            StorageAreas.Quotations => StorageAreas.Quotations,
            StorageAreas.PurchaseInvoices => StorageAreas.PurchaseInvoices,
            StorageAreas.WebsiteProductImages => StorageAreas.WebsiteProductImages,
            StorageAreas.WebsiteProductGallery => StorageAreas.WebsiteProductGallery,
            StorageAreas.WebsiteProductCatalogs => StorageAreas.WebsiteProductCatalogs,
            _ => throw new InvalidOperationException("منطقة التخزين غير مسموح بها.")
        };
    }

    private static bool IsSafeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        return fileName == Path.GetFileName(fileName)
               && fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
               && !fileName.Contains("..", StringComparison.Ordinal);
    }

    private static async Task<string> DetectMimeAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[16];

        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(
            buffer.AsMemory(0, buffer.Length),
            cancellationToken);

        if (read >= 4 &&
            buffer[0] == 0x25 &&
            buffer[1] == 0x50 &&
            buffer[2] == 0x44 &&
            buffer[3] == 0x46)
            return "application/pdf";

        if (read >= 3 &&
            buffer[0] == 0xFF &&
            buffer[1] == 0xD8 &&
            buffer[2] == 0xFF)
            return "image/jpeg";

        if (read >= 8 &&
            buffer[0] == 0x89 &&
            buffer[1] == 0x50 &&
            buffer[2] == 0x4E &&
            buffer[3] == 0x47 &&
            buffer[4] == 0x0D &&
            buffer[5] == 0x0A &&
            buffer[6] == 0x1A &&
            buffer[7] == 0x0A)
            return "image/png";

        if (read >= 12 &&
            buffer[0] == 0x52 &&
            buffer[1] == 0x49 &&
            buffer[2] == 0x46 &&
            buffer[3] == 0x46 &&
            buffer[8] == 0x57 &&
            buffer[9] == 0x45 &&
            buffer[10] == 0x42 &&
            buffer[11] == 0x50)
            return "image/webp";

        if (read >= 6)
        {
            var signature = System.Text.Encoding.ASCII.GetString(buffer, 0, 6);
            if (signature is "GIF87a" or "GIF89a")
                return "image/gif";
        }

        if (read >= 2 && buffer[0] == 0x42 && buffer[1] == 0x4D)
            return "image/bmp";

        return "application/octet-stream";
    }
}