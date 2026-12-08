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
    public class SuppliersController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public SuppliersController(InventoryDbContext context)
        {
            _context = context;
        }

        public class SupplierDto
        {
            public int Id { get; set; }
            public string? Name { get; set; }
            public string? ContactInfo { get; set; }
            public string? Email { get; set; }
            public string? DeliveryLocation { get; set; }
            public string? Address { get; set; }
            public string? TaxNumber { get; set; }
        }

        private static string CleanText(string? value) => (value ?? string.Empty).Trim();
        private static string? CleanOptional(string? value)
        {
            var cleaned = CleanText(value);
            return string.IsNullOrWhiteSpace(cleaned) ? null : cleaned;
        }

        private static SupplierDto ToDto(Supplier supplier) => new SupplierDto
        {
            Id = supplier.Id,
            Name = supplier.Name ?? string.Empty,
            ContactInfo = supplier.ContactInfo ?? string.Empty,
            Email = supplier.Email,
            DeliveryLocation = supplier.DeliveryLocation,
            Address = supplier.Address,
            TaxNumber = supplier.TaxNumber ?? string.Empty
        };

        [AllowAnonymous]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<SupplierDto>>> GetSuppliers()
        {
            var suppliers = await _context.Suppliers
                .AsNoTracking()
                .OrderByDescending(x => x.Id)
                .Select(x => new SupplierDto
                {
                    Id = x.Id,
                    Name = x.Name ?? string.Empty,
                    ContactInfo = x.ContactInfo ?? string.Empty,
                    Email = x.Email,
                    DeliveryLocation = x.DeliveryLocation,
                    Address = x.Address,
                    TaxNumber = x.TaxNumber ?? string.Empty
                })
                .ToListAsync();

            return Ok(suppliers);
        }

        [AllowAnonymous]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<SupplierDto>> GetSupplier(int id)
        {
            var supplier = await _context.Suppliers
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id);

            if (supplier == null)
                return NotFound(new { message = "المورد غير موجود" });

            return Ok(ToDto(supplier));
        }

        [AllowAnonymous]
        [HttpGet("{id:int}/products")]
        public async Task<ActionResult<IEnumerable<object>>> GetProductsBySupplier(int id)
        {
            var supplierExists = await _context.Suppliers
                .AsNoTracking()
                .AnyAsync(s => s.Id == id);

            if (!supplierExists)
                return NotFound(new { message = "المورد غير موجود" });

            var products = await _context.StockInVoucherItems
                .AsNoTracking()
                .Where(i => i.SupplierId == id)
                .Where(i => i.Product != null)
                .Select(i => new
                {
                    i.Product!.Id,
                    i.Product.Name,
                    i.Product.Code,
                    i.Product.Unit,
                    i.Product.ColorCode
                })
                .Distinct()
                .OrderBy(x => x.Name)
                .ToListAsync();

            return Ok(products);
        }

        [AllowAnonymous]
        [HttpGet("{id:int}/proudcts")]
        public Task<ActionResult<IEnumerable<object>>> GetProudctsBySupplier(int id)
        {
            return GetProductsBySupplier(id);
        }

        [HttpPost]
        public async Task<ActionResult<SupplierDto>> CreateSupplier([FromBody] SupplierDto dto)
        {
            var name = CleanText(dto.Name);
            if (string.IsNullOrWhiteSpace(name))
                return BadRequest(new { message = "اسم المورد مطلوب" });

            var exists = await _context.Suppliers
                .AsNoTracking()
                .AnyAsync(x => x.Name.Trim().ToLower() == name.ToLower());

            if (exists)
                return BadRequest(new { message = "يوجد مورد بنفس الاسم بالفعل" });

            var supplier = new Supplier
            {
                Name = name,
                ContactInfo = CleanText(dto.ContactInfo),
                Email = CleanOptional(dto.Email),
                DeliveryLocation = CleanOptional(dto.DeliveryLocation),
                Address = CleanOptional(dto.Address),
                TaxNumber = CleanText(dto.TaxNumber)
            };

            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetSupplier), new { id = supplier.Id }, ToDto(supplier));
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateSupplier(int id, [FromBody] SupplierDto dto)
        {
            var supplier = await _context.Suppliers.FindAsync(id);
            if (supplier == null)
                return NotFound(new { message = "المورد غير موجود" });

            var name = CleanText(dto.Name);
            if (string.IsNullOrWhiteSpace(name))
                return BadRequest(new { message = "اسم المورد مطلوب" });

            var duplicate = await _context.Suppliers
                .AsNoTracking()
                .AnyAsync(x => x.Id != id && x.Name.Trim().ToLower() == name.ToLower());

            if (duplicate)
                return BadRequest(new { message = "يوجد مورد بنفس الاسم بالفعل" });

            supplier.Name = name;
            supplier.ContactInfo = CleanText(dto.ContactInfo);
            supplier.Email = CleanOptional(dto.Email);
            supplier.DeliveryLocation = CleanOptional(dto.DeliveryLocation);
            supplier.Address = CleanOptional(dto.Address);
            supplier.TaxNumber = CleanText(dto.TaxNumber);

            await _context.SaveChangesAsync();
            return Ok(ToDto(supplier));
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteSupplier(int id)
        {
            var supplier = await _context.Suppliers.FindAsync(id);
            if (supplier == null)
                return NotFound(new { message = "المورد غير موجود" });

            var usedInStockIn = await _context.StockInVoucherItems
                .AsNoTracking()
                .AnyAsync(x => x.SupplierId == id);

            var usedInPurchaseInvoices = await _context.PurchaseInvoices
                .AsNoTracking()
                .AnyAsync(x => x.SupplierId == id);

            if (usedInStockIn || usedInPurchaseInvoices)
                return BadRequest(new { message = "لا يمكن حذف المورد لأنه مستخدم في سند إضافة أو فاتورة مشتريات" });

            _context.Suppliers.Remove(supplier);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
