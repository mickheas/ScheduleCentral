using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ScheduleCentral.Data;
using ScheduleCentral.Models;

namespace ScheduleCentral.Services
{
    public class DataSeeder
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly ILogger<DataSeeder> _logger;

        public DataSeeder(
            RoleManager<IdentityRole> roleManager,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext context,
            IConfiguration configuration,
            ILogger<DataSeeder> logger)
        {
            _roleManager = roleManager;
            _userManager = userManager;
            _context = context;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task SeedDataAsync()
        {
            // === 0. Ensure Default Institution Exists & Has Passcode Hash ===
            var defaultPasscode = _configuration["DefaultInstitution:Passcode"] ?? "Portal!23";
            var instHasher = new PasswordHasher<Institution>();
            var defaultInst = await _context.Institutions.FirstOrDefaultAsync(i => i.Id == 1 || i.Code == "DEFAULT");
            if (defaultInst == null)
            {
                defaultInst = new Institution
                {
                    Id = 1,
                    Name = _configuration["DefaultInstitution:Name"] ?? "ScheduleCentral Default Institution",
                    Code = "DEFAULT",
                    ContactEmail = _configuration["DefaultAdmin:Email"] ?? "mikyasabebe76@gmail.com",
                    IsActive = true,
                    CreatedAtUtc = DateTime.UtcNow
                };
                defaultInst.WorkspacePasscodeHash = instHasher.HashPassword(defaultInst, defaultPasscode);
                _context.Institutions.Add(defaultInst);
                await _context.SaveChangesAsync();
            }
            else if (string.IsNullOrWhiteSpace(defaultInst.WorkspacePasscodeHash))
            {
                defaultInst.WorkspacePasscodeHash = instHasher.HashPassword(defaultInst, defaultPasscode);
                await _context.SaveChangesAsync();
            }
            // === 1. Ensure Roles Exist ===
            string[] roleNames = {
                "Admin",
                "ProgramOfficer",
                "Instructor",
                "Student",
                "Department",
                "TopManagement"
            };

            foreach (var roleName in roleNames)
            {
                if (!await _roleManager.RoleExistsAsync(roleName))
                {
                    var result = await _roleManager.CreateAsync(new IdentityRole(roleName));
                    if (!result.Succeeded)
                    {
                        _logger.LogError("Failed to create role: {RoleName}", roleName);
                        foreach (var error in result.Errors)
                        {
                            _logger.LogError("  Role Error: {ErrorDescription}", error.Description);
                        }
                    }
                    else
                    {
                        _logger.LogInformation("Created role: {RoleName}", roleName);
                    }
                }
            }

            // === 2. Ensure Default Admin User Exists ===
            // The migration seeds the admin with mikyasabebe76@gmail.com / Admin!23
            // This seeder acts as a fallback using config values
            var adminEmail = _configuration["DefaultAdmin:Email"] ?? "mikyasabebe76@gmail.com";
            var adminPassword = _configuration["DefaultAdmin:Password"] ?? "Admin!23";
            var adminUser = await _userManager.FindByEmailAsync(adminEmail);

            if (adminUser == null)
            {
                _logger.LogInformation("Attempting to create default Admin user: {AdminEmail}", adminEmail);

                var newAdminUser = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FirstName = "Admin",
                    LastName = "User",
                    EmailConfirmed = true,
                    IsApproved = true,
                    InstitutionId = defaultInst.Id,
                    IsPlatformSuperAdmin = true
                };
                
                var result = await _userManager.CreateAsync(newAdminUser, adminPassword);

                if (result.Succeeded)
                {
                    _logger.LogInformation("Admin user created successfully. Assigning role...");
                    var roleResult = await _userManager.AddToRoleAsync(newAdminUser, "Admin");

                    if (!roleResult.Succeeded)
                    {
                        _logger.LogError("Failed to assign 'Admin' role to {AdminEmail}", adminEmail);
                        foreach (var error in roleResult.Errors)
                        {
                            _logger.LogError("  Role Error: {ErrorDescription}", error.Description);
                        }
                    }
                    else
                    {
                        _logger.LogInformation("Admin role assigned successfully.");
                    }
                    await _userManager.SetTwoFactorEnabledAsync(newAdminUser, false);
                }
                else
                {
                    _logger.LogError("Failed to create Admin user {AdminEmail}", adminEmail);
                    foreach (var error in result.Errors)
                    {
                        _logger.LogError("  User Error: {ErrorDescription}", error.Description);
                    }
                }
            }
   else
{
    _logger.LogInformation("Admin user {AdminEmail} already exists. Skipping creation.", adminEmail);
    
    bool requiresUpdate = false;

    // Self-healing: If the admin was deactivated, force-activate them
    if (!adminUser.IsApproved)
    {
        _logger.LogWarning("Admin user {AdminEmail} was deactivated! Force-activating...", adminEmail);
        adminUser.IsApproved = true;
        requiresUpdate = true;
    }

    if (!adminUser.InstitutionId.HasValue)
    {
        adminUser.InstitutionId = defaultInst.Id;
        requiresUpdate = true;
    }

    if (!adminUser.IsPlatformSuperAdmin)
    {
        adminUser.IsPlatformSuperAdmin = true;
        requiresUpdate = true;
    }

    // Existing self-healing logic
    if (await _userManager.GetTwoFactorEnabledAsync(adminUser))
    {
        _logger.LogWarning("Admin user {AdminEmail} had 2FA enabled. Force-disabling it...", adminEmail);
        await _userManager.SetTwoFactorEnabledAsync(adminUser, false);
    }

    if (!await _userManager.IsEmailConfirmedAsync(adminUser))
    {
        _logger.LogWarning("Admin user {AdminEmail} was not confirmed. Force-confirming...", adminEmail);
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(adminUser);
        await _userManager.ConfirmEmailAsync(adminUser, token);
    }

    // Save changes if the approval status was modified
    if (requiresUpdate)
    {
        var updateResult = await _userManager.UpdateAsync(adminUser);
        if (!updateResult.Succeeded)
        {
            _logger.LogError("Failed to force-activate the Admin user account.");
            foreach (var error in updateResult.Errors)
            {
                _logger.LogError("  Update Error: {ErrorDescription}", error.Description);
            }
        }
        else
        {
            _logger.LogInformation("Admin user account successfully reactivated.");
        }
    }
}

        }
    }
}