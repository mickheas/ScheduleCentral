using Microsoft.AspNetCore.Http;
using ScheduleCentral.Models;

namespace ScheduleCentral.Services
{
    public interface ITenantContext
    {
        int? CurrentInstitutionId { get; }
        string? CurrentInstitutionCode { get; }
        string? CurrentInstitutionName { get; }
        bool IsDemoMode { get; }
        bool BypassTenantFilter { get; set; }
        int? BackgroundInstitutionId { get; set; }

        void SetWorkspaceSession(Institution institution);
        void ClearWorkspaceSession();
    }

    public class HttpTenantContext : ITenantContext
    {
        public const string SessionInstitutionIdKey = "WorkspaceInstitutionId";
        public const string SessionInstitutionCodeKey = "WorkspaceInstitutionCode";
        public const string SessionInstitutionNameKey = "WorkspaceInstitutionName";
        public const string OverrideInstitutionIdItemKey = "OverrideInstitutionId";
        public const string OverrideInstitutionCodeItemKey = "OverrideInstitutionCode";
        public const string OverrideInstitutionNameItemKey = "OverrideInstitutionName";

        public const string ClaimInstitutionId = "InstitutionId";
        public const string ClaimInstitutionCode = "InstitutionCode";
        public const string ClaimInstitutionName = "InstitutionName";
        public const string ClaimPlatformSuperAdmin = "IsPlatformSuperAdmin";

        private readonly IHttpContextAccessor _httpContextAccessor;

        public HttpTenantContext(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public bool BypassTenantFilter { get; set; }
        public int? BackgroundInstitutionId { get; set; }

        public bool IsDemoMode
        {
            get
            {
                var ctx = _httpContextAccessor.HttpContext;
                if (ctx == null) return false;
                try
                {
                    return !string.IsNullOrEmpty(ctx.Session?.GetString("DemoRole"));
                }
                catch
                {
                    return false;
                }
            }
        }

        public int? CurrentInstitutionId
        {
            get
            {
                if (BackgroundInstitutionId.HasValue && BackgroundInstitutionId.Value > 0)
                    return BackgroundInstitutionId.Value;

                var ctx = _httpContextAccessor.HttpContext;
                if (ctx == null) return null;

                if (IsDemoMode)
                    return 1;

                if (ctx.Items.TryGetValue(OverrideInstitutionIdItemKey, out var itemVal) && itemVal is int overrideId)
                    return overrideId;

                if (ctx.User?.Identity?.IsAuthenticated == true)
                {
                    var claimVal = ctx.User.FindFirst(ClaimInstitutionId)?.Value;
                    if (int.TryParse(claimVal, out var claimInstId) && claimInstId > 0)
                        return claimInstId;
                }

                try
                {
                    return ctx.Session?.GetInt32(SessionInstitutionIdKey);
                }
                catch
                {
                    return null;
                }
            }
        }

        public string? CurrentInstitutionCode
        {
            get
            {
                var ctx = _httpContextAccessor.HttpContext;
                if (ctx == null) return null;

                if (IsDemoMode)
                    return "DEMO";

                if (ctx.Items.TryGetValue(OverrideInstitutionCodeItemKey, out var itemVal) && itemVal is string overrideCode)
                    return overrideCode;

                if (ctx.User?.Identity?.IsAuthenticated == true)
                {
                    var claimVal = ctx.User.FindFirst(ClaimInstitutionCode)?.Value;
                    if (!string.IsNullOrWhiteSpace(claimVal))
                        return claimVal;
                }

                try
                {
                    return ctx.Session?.GetString(SessionInstitutionCodeKey);
                }
                catch
                {
                    return null;
                }
            }
        }

        public string? CurrentInstitutionName
        {
            get
            {
                var ctx = _httpContextAccessor.HttpContext;
                if (ctx == null) return null;

                if (IsDemoMode)
                    return "Demo University";

                if (ctx.Items.TryGetValue(OverrideInstitutionNameItemKey, out var itemVal) && itemVal is string overrideName)
                    return overrideName;

                if (ctx.User?.Identity?.IsAuthenticated == true)
                {
                    var claimVal = ctx.User.FindFirst(ClaimInstitutionName)?.Value;
                    if (!string.IsNullOrWhiteSpace(claimVal))
                        return claimVal;
                }

                try
                {
                    return ctx.Session?.GetString(SessionInstitutionNameKey);
                }
                catch
                {
                    return null;
                }
            }
        }

        public void SetWorkspaceSession(Institution institution)
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            if (session == null) return;

            session.SetInt32(SessionInstitutionIdKey, institution.Id);
            session.SetString(SessionInstitutionCodeKey, institution.Code);
            session.SetString(SessionInstitutionNameKey, institution.Name);
        }

        public void ClearWorkspaceSession()
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            if (session == null) return;

            session.Remove(SessionInstitutionIdKey);
            session.Remove(SessionInstitutionCodeKey);
            session.Remove(SessionInstitutionNameKey);
        }
    }
}
