// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using ScheduleCentral.Models;
using ScheduleCentral.Services;

namespace ScheduleCentral.Areas.Identity.Pages.Account.Manage
{
    public class IndexModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ITenantContext _tenantContext;

        public IndexModel(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ITenantContext tenantContext)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _tenantContext = tenantContext;
        }

        public string Username { get; set; }
        public string Email { get; set; }
        public string Department { get; set; }
        public string InstitutionDisplay { get; set; }

        [TempData]
        public string StatusMessage { get; set; }

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {
            [StringLength(100)]
            [Display(Name = "First name")]
            public string FirstName { get; set; }

            [StringLength(100)]
            [Display(Name = "Last name")]
            public string LastName { get; set; }

            [Phone]
            [Display(Name = "Phone number")]
            public string PhoneNumber { get; set; }
        }

        private async Task LoadAsync(ApplicationUser user)
        {
            Username = await _userManager.GetUserNameAsync(user);
            Email = await _userManager.GetEmailAsync(user);
            Department = user.Department;
            var instName = _tenantContext.CurrentInstitutionName;
            var instCode = _tenantContext.CurrentInstitutionCode;
            InstitutionDisplay = !string.IsNullOrWhiteSpace(instName)
                ? (!string.IsNullOrWhiteSpace(instCode) ? $"{instName} ({instCode})" : instName)
                : "";

            Input = new InputModel
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                PhoneNumber = await _userManager.GetPhoneNumberAsync(user)
            };
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            await LoadAsync(user);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            if (!ModelState.IsValid)
            {
                await LoadAsync(user);
                return Page();
            }

            var updatedName = false;
            var trimmedFirst = Input.FirstName?.Trim();
            var trimmedLast = Input.LastName?.Trim();
            if (!string.Equals(user.FirstName, trimmedFirst, StringComparison.Ordinal))
            {
                user.FirstName = trimmedFirst;
                updatedName = true;
            }
            if (!string.Equals(user.LastName, trimmedLast, StringComparison.Ordinal))
            {
                user.LastName = trimmedLast;
                updatedName = true;
            }

            if (updatedName)
            {
                var updateResult = await _userManager.UpdateAsync(user);
                if (!updateResult.Succeeded)
                {
                    StatusMessage = "Unexpected error when trying to update your name.";
                    return RedirectToPage();
                }
            }

            var phoneNumber = await _userManager.GetPhoneNumberAsync(user);
            if (Input.PhoneNumber != phoneNumber)
            {
                var setPhoneResult = await _userManager.SetPhoneNumberAsync(user, Input.PhoneNumber);
                if (!setPhoneResult.Succeeded)
                {
                    StatusMessage = "Unexpected error when trying to set phone number.";
                    return RedirectToPage();
                }
            }

            await _signInManager.RefreshSignInAsync(user);
            StatusMessage = "Your profile has been updated.";
            return RedirectToPage();
        }
    }
}
