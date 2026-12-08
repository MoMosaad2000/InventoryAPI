// ✅ Controllers/SalesmanReviewsController.cs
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
    public class SalesmanReviewsController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public SalesmanReviewsController(InventoryDbContext context)
        {
            _context = context;
        }

        public sealed class SalesmanReviewDto
        {
            public int SalesmanId { get; set; }
            public string CustomerName { get; set; } = string.Empty;
            public decimal Rating { get; set; }
            public string? Comment { get; set; }
            public DateTime? ReviewDate { get; set; }
        }

        // GET api/SalesmanReviews?salesmanId=5
        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int? salesmanId)
        {
            var query = _context.Reviews.AsQueryable();

            if (salesmanId.HasValue)
                query = query.Where(r => r.SalesmanId == salesmanId.Value);

            var reviews = await query
                .OrderByDescending(r => r.ReviewDate)
                .Select(r => new { r.Id, r.SalesmanId, r.CustomerName, r.Rating, r.Comment, r.ReviewDate })
                .ToListAsync();

            return Ok(reviews);
        }

        // GET api/SalesmanReviews/{id}
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var review = await _context.Reviews
                .Where(r => r.Id == id)
                .Select(r => new { r.Id, r.SalesmanId, r.CustomerName, r.Rating, r.Comment, r.ReviewDate })
                .FirstOrDefaultAsync();

            if (review == null)
                return NotFound("⚠️ التقييم غير موجود.");

            return Ok(review);
        }

        // POST api/SalesmanReviews
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] SalesmanReviewDto dto)
        {
            if (dto == null)
                return BadRequest("⚠️ البيانات المرسلة غير صحيحة.");

            dto.CustomerName = dto.CustomerName?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(dto.CustomerName))
                return BadRequest("⚠️ يرجى إدخال اسم العميل.");

            if (dto.Rating < 0 || dto.Rating > 5)
                return BadRequest("⚠️ التقييم يجب أن يكون بين 0 و 5.");

            var salesmanExists = await _context.Salesmen.AnyAsync(s => s.Id == dto.SalesmanId);
            if (!salesmanExists)
                return BadRequest("⚠️ المندوب المحدد غير موجود.");

            var review = new SalesmanReview
            {
                SalesmanId = dto.SalesmanId,
                CustomerName = dto.CustomerName,
                Rating = dto.Rating,
                Comment = dto.Comment,
                ReviewDate = dto.ReviewDate ?? DateTime.UtcNow
            };

            _context.Reviews.Add(review);
            await _context.SaveChangesAsync();

            return Ok(new { review.Id, review.SalesmanId, review.CustomerName, review.Rating, review.Comment, review.ReviewDate });
        }

        // PUT api/SalesmanReviews/{id}
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] SalesmanReviewDto dto)
        {
            var review = await _context.Reviews.FindAsync(id);
            if (review == null)
                return NotFound("⚠️ التقييم غير موجود.");

            dto.CustomerName = dto.CustomerName?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(dto.CustomerName))
                return BadRequest("⚠️ يرجى إدخال اسم العميل.");

            if (dto.Rating < 0 || dto.Rating > 5)
                return BadRequest("⚠️ التقييم يجب أن يكون بين 0 و 5.");

            if (dto.SalesmanId != review.SalesmanId)
            {
                var salesmanExists = await _context.Salesmen.AnyAsync(s => s.Id == dto.SalesmanId);
                if (!salesmanExists)
                    return BadRequest("⚠️ المندوب المحدد غير موجود.");
                review.SalesmanId = dto.SalesmanId;
            }

            review.CustomerName = dto.CustomerName;
            review.Rating = dto.Rating;
            review.Comment = dto.Comment;
            review.ReviewDate = dto.ReviewDate ?? review.ReviewDate;

            await _context.SaveChangesAsync();

            return Ok(new { review.Id, review.SalesmanId, review.CustomerName, review.Rating, review.Comment, review.ReviewDate });
        }

        // DELETE api/SalesmanReviews/{id}
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var review = await _context.Reviews.FindAsync(id);
            if (review == null)
                return NotFound("⚠️ التقييم غير موجود.");

            _context.Reviews.Remove(review);
            await _context.SaveChangesAsync();

            return Ok(new { message = "✅ تم حذف التقييم بنجاح." });
        }
    }
}