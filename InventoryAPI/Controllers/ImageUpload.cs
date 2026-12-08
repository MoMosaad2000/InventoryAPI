using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace InventoryAPI.Controllers
{
    [ApiController]
    [Route("api/salesmanupload")]
    public class FileUploadController : ControllerBase
    {
        private readonly string _uploadFolder;
        private readonly string[] _allowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

        // Inject IWebHostEnvironment for robust IIS/Production path resolution
        public FileUploadController(IWebHostEnvironment env)
        {
            var webRoot = env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            _uploadFolder = Path.Combine(webRoot, "SalesmanData");

            if (!Directory.Exists(_uploadFolder))
            {
                Directory.CreateDirectory(_uploadFolder);
            }
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadFile([FromForm] SingleFileUploadDto dto)
        {
            if (dto.File == null || dto.File.Length == 0)
            {
                return BadRequest(new { success = false, message = "No file provided." });
            }

            var extension = Path.GetExtension(dto.File.FileName).ToLowerInvariant();
            if (!_allowedExtensions.Contains(extension))
            {
                return BadRequest(new { success = false, message = "Invalid file type. Allowed: JPG, JPEG, PNG, WEBP." });
            }

            var category = string.IsNullOrWhiteSpace(dto.Folder) ? "general" : dto.Folder.Trim().ToLower();
            var targetFolder = Path.Combine(_uploadFolder, category);

            if (!Directory.Exists(targetFolder))
            {
                Directory.CreateDirectory(targetFolder);
            }

            var uniqueFileName = $"{Guid.NewGuid()}{extension}";
            var filePath = Path.Combine(targetFolder, uniqueFileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await dto.File.CopyToAsync(stream);
            }

            var fileUrl = $"/SalesmanData/{category}/{uniqueFileName}";

            return Ok(new
            {
                success = true,
                url = fileUrl,
                fileName = dto.File.FileName,
                fileSize = dto.File.Length
            });
        }
    }

    public class SingleFileUploadDto
    {
        public IFormFile File { get; set; }
        public string Folder { get; set; }
    }
}