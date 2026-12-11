using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using System.Security.Claims;

namespace ScheduleCentral.Services
{
    public class InstitutionClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
    {
        private readonly ApplicationDbContext _context;

        public InstitutionClaimsPrincipalFactory(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IOptions<IdentityOptions> optionsAccessor,
            ApplicationDbContext context)
            : base(userManager, roleManager, optionsAccessor)
        {
            _context = context;
        }

        protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
        {
            var identity = await base.GenerateClaimsAsync(user);

            if (user.InstitutionId.HasValue)
            {
                identity.AddClaim(new Claim(HttpTenantContext.ClaimInstitutionId, user.InstitutionId.Value.ToString()));

                var inst = await _context.Institutions
                    .AsNoTracking()
                    .Where(i => i.Id == user.InstitutionId.Value)
                    .Select(i => new { i.Code, i.Name })
                    .FirstOrDefaultAsync();

                if (inst != null)
                {
                    identity.AddClaim(new Claim(HttpTenantContext.ClaimInstitutionCode, inst.Code));
                    identity.AddClaim(new Claim(HttpTenantContext.ClaimInstitutionName, inst.Name));
                }
            }

            if (user.IsPlatformSuperAdmin)
            {
                identity.AddClaim(new Claim(HttpTenantContext.ClaimPlatformSuperAdmin, "true"));
            }

            return identity;
        }
    }
}
