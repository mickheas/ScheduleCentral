using Microsoft.AspNetCore.Http;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using System;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ScheduleCentral.Services
{
    public interface IAuditService
    {
        Task LogAsync(
            string category,
            string action,
            string summary,
            string? entityType = null,
            string? entityId = null,
            object? details = null,
            int? institutionIdOverride = null,
            string? actorUserIdOverride = null,
            string? actorEmailOverride = null,
            string? actorRoleOverride = null,
            CancellationToken cancellationToken = default);
    }

    public class AuditService : IAuditService
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantContext _tenantContext;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<AuditService> _logger;

        public AuditService(
            ApplicationDbContext context,
            ITenantContext tenantContext,
            IHttpContextAccessor httpContextAccessor,
            ILogger<AuditService> logger)
        {
            _context = context;
            _tenantContext = tenantContext;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        public async Task LogAsync(
            string category,
            string action,
            string summary,
            string? entityType = null,
            string? entityId = null,
            object? details = null,
            int? institutionIdOverride = null,
            string? actorUserIdOverride = null,
            string? actorEmailOverride = null,
            string? actorRoleOverride = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var httpContext = _httpContextAccessor.HttpContext;
                var user = httpContext?.User;

                var instId = institutionIdOverride
                    ?? _tenantContext.CurrentInstitutionId
                    ?? 1;

                var actorUserId = actorUserIdOverride ?? user?.FindFirstValue(ClaimTypes.NameIdentifier);
                var actorEmail = actorEmailOverride ?? user?.FindFirstValue(ClaimTypes.Email) ?? user?.Identity?.Name;
                var actorName = user?.FindFirstValue(ClaimTypes.Name) ?? actorEmail;
                var actorRole = actorRoleOverride ?? string.Join(", ", user?.Claims
                    .Where(c => c.Type == ClaimTypes.Role)
                    .Select(c => c.Value)
                    .Distinct() ?? Enumerable.Empty<string>());

                var ip = httpContext?.Connection?.RemoteIpAddress?.ToString();
                string? detailsJson = null;
                if (details != null)
                {
                    detailsJson = details is string s ? s : JsonSerializer.Serialize(details);
                }

                var entry = new AuditLog
                {
                    InstitutionId = instId,
                    TimestampUtc = DateTime.UtcNow,
                    ActorUserId = Truncate(actorUserId, 450),
                    ActorEmail = Truncate(actorEmail, 256),
                    ActorName = Truncate(actorName, 150),
                    ActorRole = Truncate(string.IsNullOrWhiteSpace(actorRole) ? "Anonymous" : actorRole, 80),
                    Category = Truncate(category, 64) ?? "System",
                    Action = Truncate(action, 96) ?? "Event",
                    EntityType = Truncate(entityType, 96),
                    EntityId = Truncate(entityId, 96),
                    Summary = Truncate(summary, 600) ?? "",
                    DetailsJson = detailsJson,
                    IpAddress = Truncate(ip, 64)
                };

                _context.AuditLogs.Add(entry);
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Audit log write skipped for {Category}/{Action}: {Message}", category, action, ex.Message);
            }
        }

        private static string? Truncate(string? value, int maxLen)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= maxLen ? value : value[..maxLen];
        }
    }
}
