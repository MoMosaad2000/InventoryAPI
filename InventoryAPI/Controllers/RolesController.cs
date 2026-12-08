using InventoryAPI.Data;
using InventoryAPI.DTOs.Admin;
using InventoryAPI.Models.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace InventoryAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "AdminOrManager")]
[EnableRateLimiting("sensitive")]
public class RolesController : ControllerBase
{
    private readonly InventoryDbContext _context;
    public RolesController(InventoryDbContext context) => _context = context;
    private int CurrentUserId => int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;

    [HttpGet]
    public async Task<IActionResult> GetRoles() => Ok(new { success = true, data = await _context.Roles.Include(r => r.RolePermissions).ThenInclude(rp => rp.Permission).Select(r => new { r.Id, r.Name, r.Description, Permissions = r.RolePermissions.Select(x => new { x.PermissionId, x.Permission!.Name, x.Permission.Description, x.Permission.Category }) }).ToListAsync() });

    [HttpGet("permissions")]
    public async Task<IActionResult> GetPermissions() => Ok(new { success = true, data = await _context.Permissions.OrderBy(p => p.Category).ThenBy(p => p.Name).ToListAsync() });

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UpsertRoleDto dto)
    {
        if (await _context.Roles.AnyAsync(r => r.Name == dto.Name)) return BadRequest(new { success = false, message = "Invalid request" });
        var role = new Role { Name = dto.Name.Trim(), Description = dto.Description };
        _context.Roles.Add(role); await _context.SaveChangesAsync();
        foreach (var pid in dto.PermissionIds.Distinct()) _context.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = pid });
        _context.AuditLogs.Add(new AuditLog { UserId = CurrentUserId, Action = "ROLE_CREATE", EntityName = "Role", EntityId = role.Id });
        await _context.SaveChangesAsync();
        return Ok(new { success = true, data = new { role.Id } });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpsertRoleDto dto)
    {
        var role = await _context.Roles.Include(r => r.RolePermissions).FirstOrDefaultAsync(r => r.Id == id);
        if (role == null) return NotFound();
        role.Name = dto.Name.Trim(); role.Description = dto.Description;
        _context.RolePermissions.RemoveRange(role.RolePermissions);
        foreach (var pid in dto.PermissionIds.Distinct()) _context.RolePermissions.Add(new RolePermission { RoleId = role.Id, PermissionId = pid });
        _context.AuditLogs.Add(new AuditLog { UserId = CurrentUserId, Action = "ROLE_UPDATE", EntityName = "Role", EntityId = role.Id });
        await _context.SaveChangesAsync();
        return Ok(new { success = true });
    }
}
