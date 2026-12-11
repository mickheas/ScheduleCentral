// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using ScheduleCentral.Services;

namespace ScheduleCentral.Areas.Identity.Pages.Account
{
    public class LoginModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ILogger<LoginModel> _logger;
        private readonly ITenantContext _tenantContext;
        private readonly ApplicationDbContext _context;
        private readonly IAuditService _audit;

        public LoginModel(
            SignInManager<ApplicationUser> signInManager,
            ILogger<LoginModel> logger,
            ITenantContext tenantContext,
            ApplicationDbContext context,
            IAuditService audit)
        {
            _signInManager = signInManager;
            _logger = logger;
            _tenantContext = tenantContext;
            _context = context;
            _audit = audit;
        }

        public string ActiveInstitutionCode { get; set; } = "";
        public string ActiveInstitutionName { get; set; } = "";

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        [BindProperty]
        public InputModel Input { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public string ReturnUrl { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        [TempData]
        public string ErrorMessage { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public class InputModel
        {
            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Required]
            [EmailAddress]
            public string Email { get; set; }

            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; }

            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Display(Name = "Remember me?")]
            public bool RememberMe { get; set; }
        }

        public async Task<IActionResult> OnGetAsync(string returnUrl = null)
        {
            if (!_tenantContext.IsDemoMode && !_tenantContext.CurrentInstitutionId.HasValue)
            {
                return RedirectToAction("Access", "Institution", new { returnUrl });
            }

            ActiveInstitutionCode = _tenantContext.CurrentInstitutionCode ?? "";
            ActiveInstitutionName = _tenantContext.CurrentInstitutionName ?? "";

            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(string.Empty, ErrorMessage);
            }

            returnUrl ??= Url.Content("~/");

            // Clear the existing external cookie to ensure a clean login process
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            ReturnUrl = returnUrl;
            return Page();
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");

            if (!_tenantContext.IsDemoMode && !_tenantContext.CurrentInstitutionId.HasValue)
            {
                return RedirectToAction("Access", "Institution", new { returnUrl });
            }

            ActiveInstitutionCode = _tenantContext.CurrentInstitutionCode ?? "";
            ActiveInstitutionName = _tenantContext.CurrentInstitutionName ?? "";

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (ModelState.IsValid)
            {
                try
                {
                    var activeInstId = _tenantContext.CurrentInstitutionId!.Value;
                    var instActive = await _context.Institutions
                        .AsNoTracking()
                        .AnyAsync(i => i.Id == activeInstId && i.IsActive);
                    if (!instActive)
                    {
                        _tenantContext.ClearWorkspaceSession();
                        ModelState.AddModelError(string.Empty, "The selected institution workspace is inactive.");
                        return Page();
                    }

                    var user = await _signInManager.UserManager.FindByEmailAsync(Input.Email);
                    if (user != null && user.InstitutionId != activeInstId)
                    {
                        await _audit.LogAsync("Security", "CrossTenantSignInBlocked", $"Blocked cross-tenant login attempt for {Input.Email} against workspace {ActiveInstitutionCode}.", "ApplicationUser", user.Id, institutionIdOverride: activeInstId, actorEmailOverride: Input.Email);
                        ModelState.AddModelError(string.Empty, "This account does not belong to the active institution workspace.");
                        return Page();
                    }

                    if (user != null && user.IsApproved == false)
                    {
                        ModelState.AddModelError(string.Empty, "Your account is pending approval. Please wait for an administrator to approve your account.");
                        return Page();
                    }

                    // This doesn't count login failures towards account lockout
                    // To enable password failures to trigger account lockout, set lockoutOnFailure: true
                    var result = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: false);
                    if (result.Succeeded)
                    {
                        await _audit.LogAsync("Security", "UserSignedIn", $"User {Input.Email} signed in to {ActiveInstitutionCode}.", "ApplicationUser", user?.Id, institutionIdOverride: activeInstId, actorUserIdOverride: user?.Id, actorEmailOverride: Input.Email);
                        _logger.LogInformation("User logged in.");
                        return LocalRedirect(Url.Content("~/"));
                    }
                    if (result.RequiresTwoFactor)
                    {
                        return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
                    }
                    if (result.IsLockedOut)
                    {
                        await _audit.LogAsync("Security", "UserAccountLockedOut", $"Locked out login attempt for {Input.Email}.", "ApplicationUser", user?.Id, institutionIdOverride: activeInstId, actorEmailOverride: Input.Email);
                        _logger.LogWarning("User account locked out.");
                        return RedirectToPage("./Lockout");
                    }
                    else
                    {
                        await _audit.LogAsync("Security", "UserSignInFailed", $"Failed password login attempt for {Input.Email}.", "ApplicationUser", user?.Id, institutionIdOverride: activeInstId, actorEmailOverride: Input.Email);
                        ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                        return Page();
                    }
                }
                catch (Exception ex)
                {
                    // Log the full exception chain so we can see the real PostgreSQL error message
                    var inner = ex;
                    while (inner != null)
                    {
                        _logger.LogError("Login DB error [{Type}]: {Message}", inner.GetType().Name, inner.Message);
                        inner = inner.InnerException;
                    }

                    ModelState.AddModelError(string.Empty, "The database is temporarily unavailable. Please try again in a moment.");
                    return Page();
                }
            }

            // If we got this far, something failed, redisplay form
            return Page();
        }

    }
}
