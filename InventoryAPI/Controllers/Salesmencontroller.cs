using InventoryAPI.Controllers;
using InventoryAPI.Data;
using InventoryAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace InventoryAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class SalesmenController : ControllerBase
    {
        private readonly InventoryDbContext _context;
        private readonly IConfiguration _configuration;

        public SalesmenController(InventoryDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        public sealed class SalesmanDto
        {
            public string Name { get; set; } = string.Empty;
            public string Role { get; set; } = string.Empty;
            public string MobileNumber { get; set; } = string.Empty;
            public string? Photo { get; set; }
            public string? QrCodeImage { get; set; }
            public string? ProfileUrl { get; set; }
            public List<int> DepartmentIds { get; set; } = new();
        }

        // =========================
        // POST api/Salesmen/UploadMedia
        // =========================
        public sealed class UploadMediaDto
        {
            public IFormFile? Photo { get; set; }
            public IFormFile? QrCode { get; set; }
        }

        [HttpPost("UploadMedia")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadMedia([FromForm] UploadMediaDto dto)
        {
            try
            {
                string? photoUrl = null;
                string? qrCodeUrl = null;

                var photo = dto?.Photo;
                var qrCode = dto?.QrCode;

                if (photo != null && photo.Length > 0)
                {
                    var imgBasePath = _configuration["Uploads:SalesmenImgPath"] ?? @"D:\MMusadFolder\AreekaFarahData\Uploads\Salesmen\IMGsalesmen";
                    imgBasePath = Path.GetFullPath(imgBasePath);

                    if (!Directory.Exists(imgBasePath))
                        Directory.CreateDirectory(imgBasePath);

                    var fileName = $"{Guid.NewGuid()}_{Path.GetFileName(photo.FileName)}";
                    var fullPath = Path.Combine(imgBasePath, fileName);

                    using (var stream = new FileStream(fullPath, FileMode.Create))
                    {
                        await photo.CopyToAsync(stream);
                    }

                    photoUrl = $"/Uploads/Salesmen/IMGsalesmen/{fileName}";
                }

                if (qrCode != null && qrCode.Length > 0)
                {
                    var qrBasePath = _configuration["Uploads:SalesmenQRPath"] ?? @"D:\MMusadFolder\AreekaFarahData\Uploads\Salesmen\QRsalesmen";
                    qrBasePath = Path.GetFullPath(qrBasePath);

                    if (!Directory.Exists(qrBasePath))
                        Directory.CreateDirectory(qrBasePath);

                    var fileName = $"{Guid.NewGuid()}_{Path.GetFileName(qrCode.FileName)}";
                    var fullPath = Path.Combine(qrBasePath, fileName);

                    using (var stream = new FileStream(fullPath, FileMode.Create))
                    {
                        await qrCode.CopyToAsync(stream);
                    }

                    qrCodeUrl = $"/Uploads/Salesmen/QRsalesmen/{fileName}";
                }

                return Ok(new { Photo = photoUrl, QrCodeImage = qrCodeUrl });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"⚠️ حدث خطأ أثناء حفظ الملفات: {ex.Message}");
            }
        }

        // =========================
        // GET api/Salesmen
        // =========================
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var salesmen = await _context.Salesmen
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Role,
                    s.MobileNumber,
                    s.Photo,
                    s.QrCodeImage,
                    s.ProfileUrl,
                    Departments = s.Departments.Select(d => new {
                        d.Id,
                        d.Code,
                        d.Description,
                        d.ParentId,
                        Parent = d.Parent != null ? new { d.ParentId, d.Parent!.Code, d.Parent!.Description } : null
                    }).ToList(),
                    ReviewsCount = s.Reviews.Count,
                    AverageRating = s.Reviews.Any() ? s.Reviews.Average(r => r.Rating) : 0
                })
                .ToListAsync();

            return Ok(salesmen);
        }

        // =========================
        // GET api/Salesmen/{id}
        // =========================
        [AllowAnonymous]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var salesman = await _context.Salesmen
                .Where(s => s.Id == id)
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Role,
                    s.MobileNumber,
                    s.Photo,
                    s.QrCodeImage,
                    s.ProfileUrl,
                    Departments = s.Departments.Select(d => new {
                        d.Id,
                        d.Code,
                        d.Description,
                        d.ParentId,
                        Parent = d.Parent != null ? new { d.ParentId, d.Parent!.Code, d.Parent!.Description } : null
                    }).ToList(),
                    Reviews = s.Reviews
                        .OrderByDescending(r => r.ReviewDate)
                        .Select(r => new { r.Id, r.CustomerName, r.Rating, r.Comment, r.ReviewDate })
                        .ToList()
                })
                .FirstOrDefaultAsync();

            if (salesman == null)
                return NotFound("⚠️ المندوب غير موجود.");

            return Ok(salesman);
        }

        // =========================
        // POST api/Salesmen
        // =========================
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] SalesmanDto dto)
        {
            if (dto == null)
                return BadRequest("⚠️ البيانات المرسلة غير صحيحة.");

            dto.Name = dto.Name?.Trim() ?? string.Empty;
            dto.Role = dto.Role?.Trim() ?? string.Empty;
            dto.MobileNumber = dto.MobileNumber?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("⚠️ يرجى إدخال اسم المندوب.");

            if (string.IsNullOrWhiteSpace(dto.MobileNumber))
                return BadRequest("⚠️ يرجى إدخال رقم الموبايل.");

            var departments = await ResolveDepartmentsOrNullAsync(dto.DepartmentIds);
            if (departments == null)
                return BadRequest("⚠️ في قسم أو أكتر من الأقسام المحددة غير موجود.");

            var salesman = new Salesman
            {
                Name = dto.Name,
                Role = dto.Role,
                MobileNumber = dto.MobileNumber,
                Photo = dto.Photo,
                QrCodeImage = dto.QrCodeImage,
                ProfileUrl = dto.ProfileUrl,
                Departments = departments,
            };

            _context.Salesmen.Add(salesman);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                salesman.Id,
                salesman.Name,
                salesman.Role,
                salesman.MobileNumber,
                salesman.Photo,
                salesman.QrCodeImage,
                salesman.ProfileUrl,
                Departments = salesman.Departments.Select(d => new
                {
                    d.Id,
                    d.Code,
                    d.Description,
                    d.ParentId,
                    Parent = d.Parent != null ? new { d.ParentId, d.Parent!.Code, d.Parent!.Description } : null
                })
            });
        }

        // =========================
        // PUT api/Salesmen/{id}
        // =========================
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] SalesmanDto dto)
        {
            var salesman = await _context.Salesmen
                .Include(s => s.Departments)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (salesman == null)
                return NotFound("⚠️ المندوب غير موجود.");

            dto.Name = dto.Name?.Trim() ?? string.Empty;
            dto.Role = dto.Role?.Trim() ?? string.Empty;
            dto.MobileNumber = dto.MobileNumber?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("⚠️ يرجى إدخال اسم المندوب.");

            if (string.IsNullOrWhiteSpace(dto.MobileNumber))
                return BadRequest("⚠️ يرجى إدخال رقم الموبايل.");

            var departments = await ResolveDepartmentsOrNullAsync(dto.DepartmentIds);
            if (departments == null)
                return BadRequest("⚠️ في قسم أو أكتر من الأقسام المحددة غير موجود.");

            salesman.Name = dto.Name;
            salesman.Role = dto.Role;
            salesman.MobileNumber = dto.MobileNumber;
            salesman.Photo = dto.Photo;
            salesman.QrCodeImage = dto.QrCodeImage;
            salesman.ProfileUrl = dto.ProfileUrl;

            salesman.Departments.Clear();
            salesman.Departments.AddRange(departments);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                salesman.Id,
                salesman.Name,
                salesman.Role,
                salesman.MobileNumber,
                salesman.Photo,
                salesman.QrCodeImage,
                salesman.ProfileUrl,
                Departments = salesman.Departments.Select(d => new {
                    d.Id,
                    d.Code,
                    d.Description,
                    d.ParentId,
                    Parent = d.Parent != null ? new { d.ParentId, d.Parent!.Code, d.Parent!.Description } : null
                })
            });
        }

        // =========================
        // DELETE api/Salesmen/{id}
        // =========================
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var salesman = await _context.Salesmen.FindAsync(id);
            if (salesman == null)
                return NotFound("⚠️ المندوب غير موجود.");

            _context.Salesmen.Remove(salesman);
            await _context.SaveChangesAsync();

            return Ok(new { message = "✅ تم حذف المندوب بنجاح." });
        }

        // =========================
        // Helpers
        // =========================
        private async Task<List<SalesDepartment>?> ResolveDepartmentsOrNullAsync(List<int>? departmentIds)
        {
            if (departmentIds == null || departmentIds.Count == 0)
                return new List<SalesDepartment>();

            var distinctIds = departmentIds.Distinct().ToList();

            var departments = await _context.SalesDepartments
                .Where(d => distinctIds.Contains(d.Id))
                .ToListAsync();

            return departments.Count == distinctIds.Count ? departments : null;
        }
    }
}