using InventoryAPI.Data;
using InventoryAPI.Models;
using InventoryAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[HasPermission("Accounts.View")]
public class AccountController : ControllerBase
{
    private readonly InventoryDbContext _context;
    public AccountController(InventoryDbContext context) => _context = context;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<AccountDTO>>> GetAccounts() => Ok(await _context.Accounts.AsNoTracking().Select(a => new AccountDTO { AccountCode = a.AccountCode, AccountName = a.AccountName }).ToListAsync());

    [HttpPost]
    [HasPermission("Accounts.Manage")]
    public async Task<IActionResult> Create([FromBody] Account account)
    {
        if (string.IsNullOrWhiteSpace(account.AccountCode) || string.IsNullOrWhiteSpace(account.AccountName)) return BadRequest(new { success = false, message = "Invalid request" });
        if (await _context.Accounts.AnyAsync(a => a.AccountCode == account.AccountCode)) return Conflict(new { success = false, message = "Invalid request" });
        _context.Accounts.Add(account); await _context.SaveChangesAsync();
        return Ok(new AccountDTO { AccountCode = account.AccountCode, AccountName = account.AccountName });
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<AccountDTO>> GetByCode(string code)
    {
        var a = await _context.Accounts.AsNoTracking().Where(x => x.AccountCode == code).Select(x => new AccountDTO { AccountCode = x.AccountCode, AccountName = x.AccountName }).FirstOrDefaultAsync();
        return a == null ? NotFound(new { success = false, message = "Not found" }) : Ok(a);
    }

    [HttpDelete("{id:int}")]
    [HasPermission("Accounts.Manage")]
    public async Task<IActionResult> Delete(int id)
    {
        var acc = await _context.Accounts.FindAsync(id);
        if (acc == null) return NotFound(new { success = false, message = "Not found" });
        _context.Accounts.Remove(acc); await _context.SaveChangesAsync();
        return NoContent();
    }
}
