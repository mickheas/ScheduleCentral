using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using ScheduleCentral.Models.ViewModels;
using ScheduleCentral.Services;

namespace ScheduleCentral.Controllers
{
    [Authorize]
    public class PlatformController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITenantContext _tenantContext;

        public PlatformController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            ITenantContext tenantContext)
        {
            _context = context;
            _userManager = userManager;
            _tenantContext = tenantContext;
        }

        private async Task<bool> IsPlatformSuperAdminAsync()
        {
            if (_tenantContext.IsDemoMode) return false;
            if (User.HasClaim(HttpTenantContext.ClaimPlatformSuperAdmin, "true")) return true;
            var user = await _userManager.GetUserAsync(User);
            return user?.IsPlatformSuperAdmin == true;
        }

        [HttpGet]
        public async Task<IActionResult> Tenants()
        {
            if (!await IsPlatformSuperAdminAsync())
                return Forbid();

            var institutions = await _context.Institutions
                .AsNoTracking()
                .OrderBy(i => i.Id)
                .ToListAsync();

            var userCounts = await _context.Users
                .AsNoTracking()
                .Where(u => u.InstitutionId.HasValue)
                .GroupBy(u => u.InstitutionId!.Value)
                .ToDictionaryAsync(g => g.Key, g => g.Count());

            var deptCounts = await _context.Departments
                .IgnoreQueryFilters()
                .AsNoTracking()
                .GroupBy(d => d.InstitutionId)
                .ToDictionaryAsync(g => g.Key, g => g.Count());

            var courseCounts = await _context.Courses
                .IgnoreQueryFilters()
                .AsNoTracking()
                .GroupBy(c => c.InstitutionId)
                .ToDictionaryAsync(g => g.Key, g => g.Count());

            var offeringCounts = await _context.CourseOfferings
                .IgnoreQueryFilters()
                .AsNoTracking()
                .GroupBy(o => o.InstitutionId)
                .ToDictionaryAsync(g => g.Key, g => g.Count());

            var list = institutions.Select(i => new PlatformTenantSummaryViewModel
            {
                Id = i.Id,
                Name = i.Name,
                Code = i.Code,
                ContactEmail = i.ContactEmail,
                IsActive = i.IsActive,
                CreatedAtUtc = i.CreatedAtUtc,
                UserCount = userCounts.TryGetValue(i.Id, out var uc) ? uc : 0,
                DepartmentCount = deptCounts.TryGetValue(i.Id, out var dc) ? dc : 0,
                CourseCount = courseCounts.TryGetValue(i.Id, out var cc) ? cc : 0,
                OfferingCount = offeringCounts.TryGetValue(i.Id, out var oc) ? oc : 0
            }).ToList();

            return View(list);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            if (!await IsPlatformSuperAdminAsync())
                return Forbid();

            if (id == 1)
            {
                TempData["Error"] = "The root default institution cannot be deactivated.";
                return RedirectToAction(nameof(Tenants));
            }

            var inst = await _context.Institutions.FirstOrDefaultAsync(i => i.Id == id);
            if (inst == null) return NotFound();

            inst.IsActive = !inst.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"{inst.Name} ({inst.Code}) is now {(inst.IsActive ? "Active" : "Inactive")}.";
            return RedirectToAction(nameof(Tenants));
        }
    }
}
