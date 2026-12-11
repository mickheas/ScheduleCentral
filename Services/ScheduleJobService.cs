using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace ScheduleCentral.Services
{
    public interface IScheduleJobQueue
    {
        Task<ScheduleGenerationJob> EnqueueAsync(
            int institutionId,
            string academicYear,
            string semester,
            string? requestedByUserId,
            string? requestedByEmail,
            bool isDemo,
            string? demoSessionId,
            CancellationToken cancellationToken = default);
    }

    public interface IScheduleJobStore
    {
        void Upsert(ScheduleGenerationJob job);
        ScheduleGenerationJob? Get(Guid jobId, int institutionId);
        ScheduleGenerationJob? GetInternal(Guid jobId);
        ScheduleGenerationJob? GetLatestForTerm(int institutionId, string academicYear, string semester);
        ScheduleGenerationJob? GetActiveForTerm(int institutionId, string academicYear, string semester);
        IReadOnlyList<ScheduleGenerationJob> ListForInstitution(int institutionId, int maxCount = 20);
    }

    public class InMemoryScheduleJobStore : IScheduleJobStore
    {
        private readonly ConcurrentDictionary<Guid, ScheduleGenerationJob> _jobs = new();

        public void Upsert(ScheduleGenerationJob job) => _jobs[job.JobId] = job;

        public ScheduleGenerationJob? Get(Guid jobId, int institutionId)
        {
            if (!_jobs.TryGetValue(jobId, out var job)) return null;
            return job.InstitutionId == institutionId ? job : null;
        }

        public ScheduleGenerationJob? GetInternal(Guid jobId)
            => _jobs.TryGetValue(jobId, out var job) ? job : null;

        public ScheduleGenerationJob? GetLatestForTerm(int institutionId, string academicYear, string semester)
            => _jobs.Values
                .Where(j => j.InstitutionId == institutionId
                            && string.Equals(j.AcademicYear, academicYear, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(j.Semester, semester, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(j => j.QueuedAtUtc)
                .FirstOrDefault();

        public ScheduleGenerationJob? GetActiveForTerm(int institutionId, string academicYear, string semester)
            => _jobs.Values
                .Where(j => j.InstitutionId == institutionId
                            && string.Equals(j.AcademicYear, academicYear, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(j.Semester, semester, StringComparison.OrdinalIgnoreCase)
                            && (j.Status == ScheduleJobStatus.Queued || j.Status == ScheduleJobStatus.Running))
                .OrderByDescending(j => j.QueuedAtUtc)
                .FirstOrDefault();

        public IReadOnlyList<ScheduleGenerationJob> ListForInstitution(int institutionId, int maxCount = 20)
            => _jobs.Values
                .Where(j => j.InstitutionId == institutionId)
                .OrderByDescending(j => j.QueuedAtUtc)
                .Take(Math.Clamp(maxCount, 1, 100))
                .ToList();
    }

    public class ScheduleJobQueue : IScheduleJobQueue
    {
        private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

        private readonly IScheduleJobStore _store;

        public ScheduleJobQueue(IScheduleJobStore store)
        {
            _store = store;
        }

        public ChannelReader<Guid> Reader => _channel.Reader;

        public async Task<ScheduleGenerationJob> EnqueueAsync(
            int institutionId,
            string academicYear,
            string semester,
            string? requestedByUserId,
            string? requestedByEmail,
            bool isDemo,
            string? demoSessionId,
            CancellationToken cancellationToken = default)
        {
            var existingActive = _store.GetActiveForTerm(institutionId, academicYear, semester);
            if (existingActive != null)
            {
                return existingActive;
            }

            var job = new ScheduleGenerationJob
            {
                JobId = Guid.NewGuid(),
                InstitutionId = institutionId,
                AcademicYear = academicYear,
                Semester = semester,
                RequestedByUserId = requestedByUserId,
                RequestedByEmail = requestedByEmail,
                IsDemo = isDemo,
                DemoSessionId = demoSessionId,
                Status = ScheduleJobStatus.Queued,
                QueuedAtUtc = DateTime.UtcNow,
                Message = $"Queued schedule solver for {academicYear} Sem {semester}."
            };

            _store.Upsert(job);
            await _channel.Writer.WriteAsync(job.JobId, cancellationToken);
            return job;
        }
    }

    public class ScheduleSolverBackgroundService : BackgroundService
    {
        private readonly ScheduleJobQueue _queue;
        private readonly IScheduleJobStore _store;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ScheduleSolverBackgroundService> _logger;

        public ScheduleSolverBackgroundService(
            ScheduleJobQueue queue,
            IScheduleJobStore store,
            IServiceScopeFactory scopeFactory,
            ILogger<ScheduleSolverBackgroundService> logger)
        {
            _queue = queue;
            _store = store;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var jobId in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                var job = _store.GetInternal(jobId);
                if (job == null) continue;

                await ProcessJobAsync(job, stoppingToken);
            }
        }

        private async Task ProcessJobAsync(ScheduleGenerationJob job, CancellationToken stoppingToken)
        {
            var sw = Stopwatch.StartNew();
            job.Status = ScheduleJobStatus.Running;
            job.StartedAtUtc = DateTime.UtcNow;
            job.Message = $"Solving timetable for {job.AcademicYear} Sem {job.Semester}...";
            _store.Upsert(job);

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var tenantContext = scope.ServiceProvider.GetRequiredService<ITenantContext>();
                tenantContext.BackgroundInstitutionId = job.InstitutionId;

                ApplicationDbContext dbContext;
                bool ownsDemoContext = false;

                if (job.IsDemo && !string.IsNullOrWhiteSpace(job.DemoSessionId))
                {
                    var conn = DemoDbContextConnectionCache.GetConnection(job.DemoSessionId);
                    var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
                    optionsBuilder.UseSqlite(conn);
                    dbContext = new ApplicationDbContext(optionsBuilder.Options, httpContextAccessor: null, tenantContext: tenantContext);
                    ownsDemoContext = true;
                }
                else
                {
                    dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                }

                try
                {
                    var solver = new ScheduleSolverService(dbContext);
                    var result = await solver.GenerateAndSaveForActiveTermAsync(job.RequestedByUserId, maxSolveSeconds: 15, cancellationToken: stoppingToken);

                    sw.Stop();
                    job.DurationMs = sw.Elapsed.TotalMilliseconds;
                    job.CompletedAtUtc = DateTime.UtcNow;
                    job.SolverStatus = result.SolverStatus;
                    job.PublicationId = result.PublicationId;
                    job.MeetingsCreated = result.MeetingsCreated;
                    job.AssignmentsScheduled = result.AssignmentsScheduled;
                    job.TotalAssignments = result.TotalAssignments;

                    if (result.Success)
                    {
                        job.Status = ScheduleJobStatus.Succeeded;
                        job.Message = $"Schedule generated in {job.DurationMs:F0} ms. Meetings: {result.MeetingsCreated}, Assignments: {result.AssignmentsScheduled}/{result.TotalAssignments}.";

                        // Write tenant-scoped notification & audit entry directly on the execution context
                        var audit = new AuditLog
                        {
                            InstitutionId = job.InstitutionId,
                            TimestampUtc = DateTime.UtcNow,
                            ActorUserId = job.RequestedByUserId,
                            ActorEmail = job.RequestedByEmail,
                            ActorRole = "BackgroundSolver",
                            Category = "Schedule",
                            Action = "ScheduleGenerationSucceeded",
                            EntityType = "SchedulePublication",
                            EntityId = result.PublicationId?.ToString(),
                            Summary = $"Background solver completed for {job.AcademicYear} Sem {job.Semester}: {result.MeetingsCreated} meetings ({result.AssignmentsScheduled}/{result.TotalAssignments} assignments) in {job.DurationMs:F0} ms.",
                            DetailsJson = System.Text.Json.JsonSerializer.Serialize(new
                            {
                                job.JobId,
                                result.PublicationId,
                                result.MeetingsCreated,
                                result.AssignmentsScheduled,
                                result.TotalAssignments,
                                result.SolverStatus,
                                result.SolveDurationMs,
                                job.DurationMs
                            })
                        };
                        dbContext.AuditLogs.Add(audit);

                        var poUsers = await dbContext.UserRoles
                            .Join(dbContext.Roles.Where(r => r.Name == "ProgramOfficer" || r.Name == "Admin"),
                                ur => ur.RoleId,
                                r => r.Id,
                                (ur, _) => ur.UserId)
                            .Distinct()
                            .Join(dbContext.Users.Where(u => u.InstitutionId == job.InstitutionId),
                                uid => uid,
                                u => u.Id,
                                (uid, _) => uid)
                            .ToListAsync(stoppingToken);

                        foreach (var uid in poUsers)
                        {
                            dbContext.UserNotifications.Add(new UserNotification
                            {
                                InstitutionId = job.InstitutionId,
                                UserId = uid,
                                Title = $"Schedule generated for {job.AcademicYear} {job.Semester}",
                                Message = $"Meetings: {result.MeetingsCreated}. Assignments: {result.AssignmentsScheduled}/{result.TotalAssignments}.",
                                Url = "/Schedule",
                                Category = "Schedule",
                                CreatedAtUtc = DateTime.UtcNow
                            });
                        }

                        await dbContext.SaveChangesAsync(stoppingToken);
                    }
                    else
                    {
                        job.Status = ScheduleJobStatus.Failed;
                        job.Error = result.Error ?? "Schedule generation failed.";
                        job.Message = job.Error;

                        dbContext.AuditLogs.Add(new AuditLog
                        {
                            InstitutionId = job.InstitutionId,
                            TimestampUtc = DateTime.UtcNow,
                            ActorUserId = job.RequestedByUserId,
                            ActorEmail = job.RequestedByEmail,
                            ActorRole = "BackgroundSolver",
                            Category = "Schedule",
                            Action = "ScheduleGenerationFailed",
                            EntityType = "ScheduleGenerationJob",
                            EntityId = job.JobId.ToString(),
                            Summary = $"Background solver failed for {job.AcademicYear} Sem {job.Semester}: {job.Error}"
                        });
                        await dbContext.SaveChangesAsync(stoppingToken);
                    }
                }
                finally
                {
                    if (ownsDemoContext)
                        await dbContext.DisposeAsync();
                }
            }
            catch (Exception ex)
            {
                sw.Stop();
                job.DurationMs = sw.Elapsed.TotalMilliseconds;
                job.CompletedAtUtc = DateTime.UtcNow;
                job.Status = ScheduleJobStatus.Failed;
                job.Error = ex.Message;
                job.Message = $"Solver error: {ex.Message}";
                _logger.LogError(ex, "Background solver job {JobId} failed for institution {InstitutionId}.", job.JobId, job.InstitutionId);
            }

            _store.Upsert(job);
        }
    }
}
