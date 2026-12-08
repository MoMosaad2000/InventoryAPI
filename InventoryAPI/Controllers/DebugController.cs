using InventoryAPI.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "AdminOrManager")]
public class DebugController : ControllerBase
{
    private readonly InventoryDbContext _context;
    public DebugController(InventoryDbContext context) => _context = context;
    [HttpGet("db-info")]
    public IActionResult GetDbInfo()
    {
        var conn = _context.Database.GetDbConnection();
        return Ok(new { conn.Database, conn.DataSource, State = conn.State.ToString() });
    }
    [HttpGet("products-count")]
    public async Task<IActionResult> GetProductsCount() => Ok(new { ProductsCount = await _context.Products.CountAsync() });
}
