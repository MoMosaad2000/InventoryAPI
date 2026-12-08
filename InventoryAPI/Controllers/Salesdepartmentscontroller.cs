// ✅ Controllers/SalesDepartmentsController.cs
using InventoryAPI.Data;
using InventoryAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class SalesDepartmentsController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public SalesDepartmentsController(InventoryDbContext context)
        {
            _context = context;
        }

        public sealed class SalesDepartmentDto
        {
            public string Code { get; set; } = string.Empty;
            public string Description { get; set; } = string.Empty;

            // null = القسم ده رئيسي / لو فيه قيمة = تفريعة تابعة للـ Id ده
            public int? ParentId { get; set; }
        }

        // =========================
        // GET api/SalesDepartments
        // كل الأقسام الرئيسية وتحت كل واحد الأقسام الفرعية بتاعته
        // =========================
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var mainDepartments = await _context.SalesDepartments
                .Where(d => d.ParentId == null)
                .Select(d => new
                {
                    d.Id,
                    d.Code,
                    d.Description,
                    Children = d.Children
                        .Select(c => new { c.Id, c.Code, c.Description })
                        .ToList()
                })
                .ToListAsync();

            return Ok(mainDepartments);
        }

        // =========================
        // GET api/SalesDepartments/{id}
        // =========================
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var department = await _context.SalesDepartments
                .Where(d => d.Id == id)
                .Select(d => new
                {
                    d.Id,
                    d.Code,
                    d.Description,
                    d.ParentId,
                    ParentDescription = d.Parent != null ? d.Parent.Description : null,
                    Children = d.Children.Select(c => new { c.Id, c.Code, c.Description }).ToList()
                })
                .FirstOrDefaultAsync();

            if (department == null)
                return NotFound("⚠️ القسم غير موجود.");

            return Ok(department);
        }

        // =========================
        // GET api/SalesDepartments/{parentId}/children
        // =========================
        [HttpGet("{parentId:int}/children")]
        public async Task<IActionResult> GetChildren(int parentId)
        {
            var children = await _context.SalesDepartments
                .Where(d => d.ParentId == parentId)
                .Select(d => new { d.Id, d.Code, d.Description })
                .ToListAsync();

            return Ok(children);
        }

        // =========================
        // POST api/SalesDepartments
        // إنشاء قسم رئيسي (ParentId = null) أو تفريعة (ParentId = آي دي القسم الرئيسي)
        // =========================
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] SalesDepartmentDto dto)
        {
            if (dto == null)
                return BadRequest("⚠️ البيانات المرسلة غير صحيحة.");

            dto.Code = dto.Code?.Trim() ?? string.Empty;
            dto.Description = dto.Description?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(dto.Code))
                return BadRequest("⚠️ يرجى إدخال الرمز.");

            if (string.IsNullOrWhiteSpace(dto.Description))
                return BadRequest("⚠️ يرجى إدخال الوصف.");

            var codeExists = await _context.SalesDepartments.AnyAsync(d => d.Code == dto.Code);
            if (codeExists)
                return BadRequest("⚠️ الرمز ده مستخدم قبل كده لقسم تاني.");

            if (dto.ParentId.HasValue)
            {
                var parentExists = await _context.SalesDepartments.AnyAsync(d => d.Id == dto.ParentId.Value);
                if (!parentExists)
                    return BadRequest("⚠️ القسم الرئيسي المحدد غير موجود.");
            }

            var department = new SalesDepartment
            {
                Code = dto.Code,
                Description = dto.Description,
                ParentId = dto.ParentId
            };

            _context.SalesDepartments.Add(department);
            await _context.SaveChangesAsync();

            return Ok(new { department.Id, department.Code, department.Description, department.ParentId });
        }

        // =========================
        // PUT api/SalesDepartments/{id}
        // =========================
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] SalesDepartmentDto dto)
        {
            var department = await _context.SalesDepartments.FindAsync(id);
            if (department == null)
                return NotFound("⚠️ القسم غير موجود.");

            dto.Code = dto.Code?.Trim() ?? string.Empty;
            dto.Description = dto.Description?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(dto.Code))
                return BadRequest("⚠️ يرجى إدخال الرمز.");

            if (string.IsNullOrWhiteSpace(dto.Description))
                return BadRequest("⚠️ يرجى إدخال الوصف.");

            var codeUsedByAnother = await _context.SalesDepartments
                .AnyAsync(d => d.Code == dto.Code && d.Id != id);
            if (codeUsedByAnother)
                return BadRequest("⚠️ الرمز ده مستخدم قبل كده لقسم تاني.");

            if (dto.ParentId.HasValue)
            {
                if (dto.ParentId.Value == id)
                    return BadRequest("⚠️ القسم لا يمكن أن يكون تابع لنفسه.");

                var parentExists = await _context.SalesDepartments.AnyAsync(d => d.Id == dto.ParentId.Value);
                if (!parentExists)
                    return BadRequest("⚠️ القسم الرئيسي المحدد غير موجود.");

                // منع تحويل قسم رئيسي ليه تفريعات إلى تفريعة (يسيب تفريعاته يتيمة)
                var hasChildren = await _context.SalesDepartments.AnyAsync(d => d.ParentId == id);
                if (hasChildren)
                    return BadRequest("⚠️ لا يمكن تحويل هذا القسم إلى تفريعة لأن له أقسام فرعية تابعة له.");
            }

            department.Code = dto.Code;
            department.Description = dto.Description;
            department.ParentId = dto.ParentId;

            await _context.SaveChangesAsync();

            return Ok(new { department.Id, department.Code, department.Description, department.ParentId });
        }

        // =========================
        // DELETE api/SalesDepartments/{id}
        // =========================
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var department = await _context.SalesDepartments.FindAsync(id);
            if (department == null)
                return NotFound("⚠️ القسم غير موجود.");

            var hasChildren = await _context.SalesDepartments.AnyAsync(d => d.ParentId == id);
            if (hasChildren)
                return BadRequest("⚠️ لا يمكن حذف هذا القسم لأن له أقسام فرعية تابعة له. احذف التفريعات الأول.");

            _context.SalesDepartments.Remove(department);
            await _context.SaveChangesAsync();

            // ملحوظة: حذف القسم بيشيل تلقائيًا ربط المناديب بيه من جدول SalesmanDepartments
            // (Cascade) من غير ما يمسح المندوب نفسه أو تقييماته.
            return Ok(new { message = "✅ تم حذف القسم بنجاح." });
        }
    }
}