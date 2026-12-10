using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Identity;

namespace LibraryManagementSystem.Data
{
    public static class DbSeeder
    {
        public static async Task SeedDatabaseAsync(IServiceProvider serviceProvider, IConfiguration configuration)
        {
            var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

            try
            {
                var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                var userManager = serviceProvider.GetRequiredService<UserManager<LibraryMember>>();

                string[] roles = { "Admin", "Member" };
                foreach (var role in roles)
                {
                    if (!await roleManager.RoleExistsAsync(role))
                    {
                        await roleManager.CreateAsync(new IdentityRole(role));
                    }
                }

                var existingAdmins = await userManager.GetUsersInRoleAsync("Admin");
                if (existingAdmins.Count == 0)
                {
                    var adminPassword = configuration["AdminPassword"];
                    if (string.IsNullOrWhiteSpace(adminPassword))
                    {
                        logger.LogWarning(
                            "No Admin user exists and AdminPassword is not configured. " +
                            "Set it via 'dotnet user-secrets set \"AdminPassword\" \"<StrongPassword>\"' " +
                            "or the AdminPassword environment variable before restarting.");
                        return;
                    }

                    var adminUser = new LibraryMember
                    {
                        UserName = "admin",
                        Email = "admin@library.local",
                        EmailConfirmed = true
                    };

                    var result = await userManager.CreateAsync(adminUser, adminPassword);
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(adminUser, "Admin");
                        logger.LogInformation("Default Admin user seeded successfully.");
                    }
                    else
                    {
                        var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                        logger.LogError("Failed to seed default Admin user: {Errors}", errors);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred while seeding the database.");
            }
        }
    }
}
