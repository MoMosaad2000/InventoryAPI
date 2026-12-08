using InventoryAPI.Models.Auth;
using InventoryAPI.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace InventoryAPI.Data
{
    public static class SeedData
    {
        public static async Task InitializeAsync(InventoryDbContext context, IConfiguration configuration)
        {
            Console.WriteLine("🔥 Seeding Started...");

            await SeedRoles(context);
            await SeedPermissions(context);
            await SeedWarehouses(context);
            await SeedCategories(context);
            await SeedSubCategories(context);
            await SeedProducts(context);
            await SeedUsers(context, configuration);

            Console.WriteLine("✅ Seeding Finished");
        }

        private static async Task SeedRoles(InventoryDbContext context)
        {
            if (await context.Roles.AnyAsync()) return;

            var roles = new List<Role>
            {
                new Role { Name = "Admin" },
                new Role { Name = "Owner" },
                new Role { Name = "Manager" },
                new Role { Name = "Accountant" },
                new Role { Name = "Storekeeper" },
                new Role { Name = "SalesRep" },
                new Role { Name = "Carpenter" },
            };

            await context.Roles.AddRangeAsync(roles);
            await context.SaveChangesAsync();

            Console.WriteLine("✅ Roles Seeded");
        }

        private static async Task SeedPermissions(InventoryDbContext context)
        {
            var names = new[]
            {
                "*", "dashboard:view", "users:manage", "roles:manage", "audit:view",
                "warehouses:manage", "categories:manage", "products:coding", "stock:transfer", "stock:in", "stock:out",
                "material:issue", "stock:reports", "purchase:manage", "quotation:manage", "sales:manage",
                "final:product", "operation:order", "operation:cost", "cost:reports", "maintenance:manage",
                "Accounts.View", "Accounts.Manage", "website-products:manage", "sales:technical-specifications"
            };
            foreach (var name in names)
            {
                if (!await context.Permissions.AnyAsync(p => p.Name == name))
                {
                    context.Permissions.Add(new Permission
                    {
                        Name = name,
                        Description = name == "sales:technical-specifications"
                            ? "المواصفات الفنية لطلبات العملاء"
                            : name,
                        Category = name == "sales:technical-specifications"
                            ? "Sales"
                            : (name.Contains('.') ? "Backend" : "Pages")
                    });
                }
            }
            await context.SaveChangesAsync();

            var admin = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");
            var manager = await context.Roles.FirstOrDefaultAsync(r => r.Name == "Manager");
            var allPerms = await context.Permissions.ToListAsync();
            if (admin != null)
            {
                foreach (var perm in allPerms)
                    if (!await context.RolePermissions.AnyAsync(rp => rp.RoleId == admin.Id && rp.PermissionId == perm.Id))
                        context.RolePermissions.Add(new RolePermission { RoleId = admin.Id, PermissionId = perm.Id });
            }
            if (manager != null)
            {
                foreach (var perm in allPerms.Where(p => p.Name is "dashboard:view" or "users:manage" or "roles:manage" or "audit:view"))
                    if (!await context.RolePermissions.AnyAsync(rp => rp.RoleId == manager.Id && rp.PermissionId == perm.Id))
                        context.RolePermissions.Add(new RolePermission { RoleId = manager.Id, PermissionId = perm.Id });
            }
            await context.SaveChangesAsync();
            Console.WriteLine("✅ Permissions Seeded");
        }

        private static async Task SeedWarehouses(InventoryDbContext context)
        {
            if (await context.Warehouses.AnyAsync()) return;

            var warehouses = new List<Warehouse>
            {
                new Warehouse { Name = "Main Warehouse" },
                new Warehouse { Name = "Secondary Warehouse" }
            };

            await context.Warehouses.AddRangeAsync(warehouses);
            await context.SaveChangesAsync();

            Console.WriteLine("✅ Warehouses Seeded");
        }

        private static async Task SeedCategories(InventoryDbContext context)
        {
            if (await context.Categories.AnyAsync()) return;

            var categories = new List<Category>
            {
                new Category { Name = "Furniture" },
                new Category { Name = "Raw Materials" }
            };

            await context.Categories.AddRangeAsync(categories);
            await context.SaveChangesAsync();

            Console.WriteLine("✅ Categories Seeded");
        }

        private static async Task SeedSubCategories(InventoryDbContext context)
        {
            if (await context.SubCategories.AnyAsync()) return;

            var subCategories = new List<SubCategory>
            {
                new SubCategory { Name = "Chairs", CategoryId = 1 },
                new SubCategory { Name = "Tables", CategoryId = 1 }
            };

            await context.SubCategories.AddRangeAsync(subCategories);
            await context.SaveChangesAsync();

            Console.WriteLine("✅ SubCategories Seeded");
        }

        private static async Task SeedProducts(InventoryDbContext context)
        {
            if (await context.Products.AnyAsync()) return;

            var products = new List<Product>
            {
                new Product
                {
                    Name = "Chair Model A",
                    Code = "CHAIR-A",
                    SubCategoryId = 1,
                    WarehouseId = 1,
                    Quantity = 100,
                    Price = 50,
                    Unit = "Piece"
                },
                new Product
                {
                    Name = "Table Model B",
                    Code = "TABLE-B",
                    SubCategoryId = 2,
                    WarehouseId = 2,
                    Quantity = 50,
                    Price = 150,
                    Unit = "Piece"
                }
            };

            await context.Products.AddRangeAsync(products);
            await context.SaveChangesAsync();

            Console.WriteLine("✅ Products Seeded");
        }

        private static async Task SeedUsers(InventoryDbContext context, IConfiguration configuration)
        {
            if (await context.Users.AnyAsync()) return;

            var adminPassword = Environment.GetEnvironmentVariable("BOOTSTRAP_ADMIN_PASSWORD") ?? configuration["Bootstrap:AdminPassword"] ?? "ChangeMe@12345";
            var hashedPw = BCrypt.Net.BCrypt.HashPassword(adminPassword, 12);

            var users = new List<User>
            {
                new User { Username = "admin", DisplayName = "System Admin", PasswordHash = hashedPw, RoleId = 1, IsActive = true, IsMaster = true }
            };

            await context.Users.AddRangeAsync(users);
            await context.SaveChangesAsync();

            Console.WriteLine("✅ Users Seeded");
        }
    }
}