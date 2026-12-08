using InventoryAPI.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.IdentityModel.Tokens.Jwt;

namespace InventoryAPI.Security
{
    public class JwtAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly InventoryDbContext _context;

        public JwtAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            InventoryDbContext context)
            : base(options, logger, encoder)
        {
            _context = context;
        }

        protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            // allow swagger / anonymous endpoints
            var endpoint = Context.GetEndpoint();
            if (endpoint?.Metadata?.GetMetadata<Microsoft.AspNetCore.Authorization.IAllowAnonymous>() != null)
                return AuthenticateResult.NoResult();

            if (!Request.Headers.TryGetValue("Authorization", out var authHeaderValues))
                return AuthenticateResult.Fail("Missing Authorization Header");

            var authHeader = authHeaderValues.ToString();

            if (!authHeader.StartsWith("Bearer "))
                return AuthenticateResult.Fail("Invalid Authorization Header");

            var token = authHeader["Bearer ".Length..].Trim();

            try
            {
                var handler = new JwtSecurityTokenHandler();

                if (!handler.CanReadToken(token))
                    return AuthenticateResult.Fail("Invalid JWT");

                var jwt = handler.ReadJwtToken(token);

                var userId = jwt.Claims.FirstOrDefault(c =>
                    c.Type == ClaimTypes.NameIdentifier ||
                    c.Type == "nameid")?.Value;

                if (!int.TryParse(userId, out int id))
                    return AuthenticateResult.Fail("Invalid UserId");

                var user = await _context.Users
                    .Include(u => u.Role)
                        .ThenInclude(r => r.RolePermissions)
                            .ThenInclude(rp => rp.Permission)
                    .FirstOrDefaultAsync(u => u.Id == id);

                if (user == null || !user.IsActive)
                    return AuthenticateResult.Fail("User not found");

                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Name, user.Username ?? ""),
                    new Claim(ClaimTypes.Role, user.Role?.Name ?? "")
                };

                var permissions = user.Role?.RolePermissions?
                    .Select(x => x.Permission?.Name)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .ToList();

                if (permissions?.Any() == true)
                {
                    claims.Add(new Claim("Permissions", string.Join(",", permissions)));
                }

                var identity = new ClaimsIdentity(claims, Scheme.Name);
                var principal = new ClaimsPrincipal(identity);
                var ticket = new AuthenticationTicket(principal, Scheme.Name);

                return AuthenticateResult.Success(ticket);
            }
            catch
            {
                return AuthenticateResult.Fail("Token processing failed");
            }
        }
    }
}