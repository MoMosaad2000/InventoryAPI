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
    public class CustomersController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public CustomersController(InventoryDbContext context)
        {
            _context = context;
        }

        public class CustomerDto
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

        private static CustomerDto ToDto(Customer customer) => new CustomerDto
        {
            Id = customer.Id,
            Name = customer.Name ?? string.Empty,
            ContactInfo = customer.ContactInfo ?? string.Empty,
            Email = customer.Email,
            DeliveryLocation = customer.DeliveryLocation,
            Address = customer.Address,
            TaxNumber = customer.TaxNumber
        };

        [AllowAnonymous]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CustomerDto>>> GetCustomers()
        {
            var customers = await _context.Customers
                .AsNoTracking()
                .OrderByDescending(x => x.Id)
                .Select(x => new CustomerDto
                {
                    Id = x.Id,
                    Name = x.Name ?? string.Empty,
                    ContactInfo = x.ContactInfo ?? string.Empty,
                    Email = x.Email,
                    DeliveryLocation = x.DeliveryLocation,
                    Address = x.Address,
                    TaxNumber = x.TaxNumber
                })
                .ToListAsync();

            return Ok(customers);
        }

        [AllowAnonymous]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<CustomerDto>> GetCustomer(int id)
        {
            var customer = await _context.Customers
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (customer == null)
                return NotFound(new { message = "العميل غير موجود" });

            return Ok(ToDto(customer));
        }

        [HttpPost]
        public async Task<ActionResult<CustomerDto>> CreateCustomer([FromBody] CustomerDto dto)
        {
            var name = CleanText(dto.Name);
            if (string.IsNullOrWhiteSpace(name))
                return BadRequest(new { message = "اسم العميل مطلوب" });

            var exists = await _context.Customers
                .AsNoTracking()
                .AnyAsync(x => x.Name.Trim().ToLower() == name.ToLower());

            if (exists)
                return BadRequest(new { message = "يوجد عميل بنفس الاسم بالفعل" });

            var customer = new Customer
            {
                Name = name,
                ContactInfo = CleanText(dto.ContactInfo),
                Email = CleanOptional(dto.Email),
                DeliveryLocation = CleanOptional(dto.DeliveryLocation),
                Address = CleanOptional(dto.Address),
                TaxNumber = CleanOptional(dto.TaxNumber)
            };

            _context.Customers.Add(customer);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetCustomer), new { id = customer.Id }, ToDto(customer));
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateCustomer(int id, [FromBody] CustomerDto dto)
        {
            var customer = await _context.Customers.FindAsync(id);
            if (customer == null)
                return NotFound(new { message = "العميل غير موجود" });

            var name = CleanText(dto.Name);
            if (string.IsNullOrWhiteSpace(name))
                return BadRequest(new { message = "اسم العميل مطلوب" });

            var duplicate = await _context.Customers
                .AsNoTracking()
                .AnyAsync(x => x.Id != id && x.Name.Trim().ToLower() == name.ToLower());

            if (duplicate)
                return BadRequest(new { message = "يوجد عميل بنفس الاسم بالفعل" });

            customer.Name = name;
            customer.ContactInfo = CleanText(dto.ContactInfo);
            customer.Email = CleanOptional(dto.Email);
            customer.DeliveryLocation = CleanOptional(dto.DeliveryLocation);
            customer.Address = CleanOptional(dto.Address);
            customer.TaxNumber = CleanOptional(dto.TaxNumber);

            await _context.SaveChangesAsync();
            return Ok(ToDto(customer));
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteCustomer(int id)
        {
            var customer = await _context.Customers.FindAsync(id);
            if (customer == null)
                return NotFound(new { message = "العميل غير موجود" });

            var hasSalesOrders = await _context.SalesOrders
                .AsNoTracking()
                .AnyAsync(x => x.CustomerId == id);

            var hasStockOutVouchers = await _context.StockOutVouchers
                .AsNoTracking()
                .AnyAsync(x => x.CustomerId == id);

            if (hasSalesOrders || hasStockOutVouchers)
                return BadRequest(new { message = "لا يمكن حذف العميل لأنه مستخدم في أوامر بيع أو سندات صرف" });

            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
