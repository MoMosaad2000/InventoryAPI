using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
namespace InventoryAPI.Security;
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class HasPermissionAttribute : Attribute, IAuthorizationFilter
{
    private readonly string _permissionName;
    public HasPermissionAttribute(string permissionName) => _permissionName = permissionName;
    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (!user.Identity?.IsAuthenticated ?? true) { context.Result = new UnauthorizedObjectResult(new { success = false, message = "Unauthorized" }); return; }
        var raw = user.FindFirst("Permissions")?.Value ?? string.Empty;
        var permissions = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!permissions.Contains("*") && !permissions.Contains(_permissionName, StringComparer.OrdinalIgnoreCase)) context.Result = new ForbidResult();
    }
}
