using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using ScheduleCentral.Models.ViewModels;
using ScheduleCentral.Services;

namespace ScheduleCentral.Controllers
{
    [AllowAnonymous]
    public class InstitutionController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IPasswordHasher<Institution> _institutionHasher;
        private readonly ITenantContext _tenantContext;
        private readonly IAuditService _audit;
        private readonly ILogger<InstitutionController> _logger;

        public InstitutionController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IPasswordHasher<Institution> institutionHasher,
            ITenantContext tenantContext,
            IAuditService audit,
            ILogger<InstitutionController> logger)
        {
            _context = context;
            _userManager = userManager;
            _signInManager = signInManager;
            _institutionHasher = institutionHasher;
            _tenantContext = tenantContext;
            _audit = audit;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Access(string? returnUrl = null)
        {
            ViewBag.ActiveInstitutionCode = _tenantContext.CurrentInstitutionCode;
            ViewBag.ActiveInstitutionName = _tenantContext.CurrentInstitutionName;
            ViewBag.IsAuthenticated = User?.Identity?.IsAuthenticated ?? false;

            return View(new InstitutionAccessViewModel
            {
                ReturnUrl = returnUrl
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("InstitutionAccessLimit")]
        public async Task<IActionResult> Access(InstitutionAccessViewModel model)
        {
            ViewBag.ActiveInstitutionCode = _tenantContext.CurrentInstitutionCode;
            ViewBag.ActiveInstitutionName = _tenantContext.CurrentInstitutionName;
            ViewBag.IsAuthenticated = User?.Identity?.IsAuthenticated ?? false;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var code = (model.Code ?? "").Trim().ToUpperInvariant();
            var institution = await _context.Institutions
                .AsNoTracking()
                .FirstOrDefaultAsync(i => i.Code == code);

            if (institution == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid institution code or workspace passcode.");
                return View(model);
            }

            if (!institution.IsActive)
            {
                ModelState.AddModelError(string.Empty, "This institution workspace is currently inactive.");
                return View(model);
            }

            var verify = _institutionHasher.VerifyHashedPassword(institution, institution.WorkspacePasscodeHash, model.Passcode ?? "");
            if (verify == PasswordVerificationResult.Failed)
            {
                await _audit.LogAsync("Security", "WorkspaceAccessDenied", $"Failed workspace passcode attempt for {institution.Code}.", "Institution", institution.Id.ToString(), institutionIdOverride: institution.Id);
                ModelState.AddModelError(string.Empty, "Invalid institution code or workspace passcode.");
                return View(model);
            }

            if (User?.Identity?.IsAuthenticated == true)
            {
                var currentClaimInst = User.FindFirst(HttpTenantContext.ClaimInstitutionId)?.Value;
                if (!string.Equals(currentClaimInst, institution.Id.ToString(), StringComparison.Ordinal))
                {
                    await _signInManager.SignOutAsync();
                }
            }

            _tenantContext.SetWorkspaceSession(institution);
            await _audit.LogAsync("Institution", "WorkspaceUnlocked", $"Unlocked Stage-1 workspace for {institution.Name} ({institution.Code}).", "Institution", institution.Id.ToString(), institutionIdOverride: institution.Id);
            TempData["Success"] = $"Workspace unlocked for {institution.Name} ({institution.Code}). Continue to Stage 2 to sign in with your role account.";

            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View(new InstitutionRegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("InstitutionSignUpLimit")]
        public async Task<IActionResult> Register(InstitutionRegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var normalizedCode = (model.InstitutionCode ?? "").Trim().ToUpperInvariant();
            var instName = (model.InstitutionName ?? "").Trim();
            var adminEmail = (model.AdminEmail ?? "").Trim();
            var contactEmail = string.IsNullOrWhiteSpace(model.ContactEmail) ? adminEmail : model.ContactEmail.Trim();

            if (string.Equals(normalizedCode, "DEMO", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(model.InstitutionCode), "The code 'DEMO' is reserved.");
                return View(model);
            }

            if (await _context.Institutions.AsNoTracking().AnyAsync(i => i.Code == normalizedCode))
            {
                ModelState.AddModelError(nameof(model.InstitutionCode), "This institution code is already registered.");
                return View(model);
            }

            var existingUser = await _userManager.FindByEmailAsync(adminEmail);
            if (existingUser != null)
            {
                ModelState.AddModelError(nameof(model.AdminEmail), "An account with this email already exists.");
                return View(model);
            }

            var institution = new Institution
            {
                Name = instName,
                Code = normalizedCode,
                ContactEmail = contactEmail,
                IsActive = true,
                CreatedAtUtc = DateTime.UtcNow
            };
            institution.WorkspacePasscodeHash = _institutionHasher.HashPassword(institution, model.WorkspacePasscode);

            _context.Institutions.Add(institution);
            await _context.SaveChangesAsync();

            var defaultRoomTypes = new[]
            {
                new RoomType { InstitutionId = institution.Id, Name = "Lecture Hall", Description = "Additional seating" },
                new RoomType { InstitutionId = institution.Id, Name = "Computer Lab", Description = "Workstations provided" },
                new RoomType { InstitutionId = institution.Id, Name = "Design Studio", Description = "Drafting tables and open space" },
                new RoomType { InstitutionId = institution.Id, Name = "Lecture Room", Description = "Standard tier seating" },
                new RoomType { InstitutionId = institution.Id, Name = "Projector Room", Description = "Standard tier seating room with projector" }
            };
            _context.RoomTypes.AddRange(defaultRoomTypes);
            await _context.SaveChangesAsync();

            var adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FirstName = model.AdminFirstName.Trim(),
                LastName = model.AdminLastName.Trim(),
                EmailConfirmed = true,
                IsApproved = true,
                InstitutionId = institution.Id,
                IsPlatformSuperAdmin = false,
                RegisteredAtUtc = DateTime.UtcNow
            };

            var createUserResult = await _userManager.CreateAsync(adminUser, model.AdminPassword);
            if (!createUserResult.Succeeded)
            {
                _context.RoomTypes.RemoveRange(defaultRoomTypes);
                _context.Institutions.Remove(institution);
                await _context.SaveChangesAsync();

                foreach (var error in createUserResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(model);
            }

            var roleResult = await _userManager.AddToRoleAsync(adminUser, "Admin");
            if (!roleResult.Succeeded)
            {
                _logger.LogWarning("Failed to assign Admin role to new institution admin {Email}", adminEmail);
            }

            if (User?.Identity?.IsAuthenticated == true)
            {
                await _signInManager.SignOutAsync();
            }

            _tenantContext.SetWorkspaceSession(institution);
            await _audit.LogAsync("Institution", "InstitutionRegistered", $"Registered new institution {institution.Name} ({institution.Code}) with admin {adminEmail}.", "Institution", institution.Id.ToString(), institutionIdOverride: institution.Id, actorUserIdOverride: adminUser.Id, actorEmailOverride: adminEmail, actorRoleOverride: "Admin");
            _logger.LogInformation("Registered new SaaS institution {Code} ({Name})", institution.Code, institution.Name);

            TempData["Success"] = $"Institution '{institution.Name}' ({institution.Code}) is now active! Stage 1 workspace is unlocked — sign in below as {adminEmail} to configure your users and departments.";
            return RedirectToPage("/Account/Login", new { area = "Identity" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ExitWorkspace(string? returnUrl = null)
        {
            var prevInstId = _tenantContext.CurrentInstitutionId;
            var prevCode = _tenantContext.CurrentInstitutionCode;

            if (User?.Identity?.IsAuthenticated == true)
            {
                await _signInManager.SignOutAsync();
            }

            if (prevInstId.HasValue)
            {
                await _audit.LogAsync("Institution", "WorkspaceExited", $"Exited institution workspace ({prevCode}).", "Institution", prevInstId.Value.ToString(), institutionIdOverride: prevInstId.Value);
            }

            _tenantContext.ClearWorkspaceSession();
            TempData["Info"] = "Exited institution workspace.";

            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction(nameof(Access));
        }
    }
}
