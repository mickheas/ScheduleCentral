using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using ScheduleCentral.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ScheduleCentral.Controllers.Api
{
    /// <summary>
    /// Public REST API surface and tenant-scoped job endpoints for ScheduleCentral.
    /// </summary>
    [ApiController]
    [Route("api/v1")]
    [Produces("application/json")]
    public class PublicScheduleApiController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantContext _tenantContext;
        private readonly IScheduleJobStore _jobStore;

        public PublicScheduleApiController(
            ApplicationDbContext context,
            ITenantContext tenantContext,
            IScheduleJobStore jobStore)
        {
            _context = context;
            _tenantContext = tenantContext;
            _jobStore = jobStore;
        }

        /// <summary>
        /// Lists all active institutions available on the platform.
        /// </summary>
        [HttpGet("institutions")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(IEnumerable<ApiInstitutionDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<ApiInstitutionDto>>> GetInstitutions()
        {
            var institutions = await _context.Institutions
                .AsNoTracking()
                .Where(i => i.IsActive)
                .OrderBy(i => i.Name)
                .Select(i => new ApiInstitutionDto
                {
                    Id = i.Id,
                    Code = i.Code,
                    Name = i.Name
                })
                .ToListAsync();

            return Ok(institutions);
        }

        /// <summary>
        /// Lists available published academic years, programs, and sections for an active institution.
        /// </summary>
        [HttpGet("schedules/filters")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ApiScheduleFiltersDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ApiScheduleFiltersDto>> GetScheduleFilters(
            [FromQuery] string? institutionCode = null,
            [FromQuery] int? institutionId = null,
            [FromQuery] string? academicYear = null,
            [FromQuery] string? semester = null,
            [FromQuery] string? program = null,
            [FromQuery] string? programType = null)
        {
            var inst = await ResolvePublicInstitutionAsync(institutionCode, institutionId);
            if (inst == null)
                return NotFound(new { error = "Active institution not found." });

            HttpContext.Items[HttpTenantContext.OverrideInstitutionIdItemKey] = inst.Id;

            var approvedPubs = await _context.SchedulePublications
                .AsNoTracking()
                .Where(p => p.InstitutionId == inst.Id && p.Status == SchedulePublicationStatus.Approved)
                .OrderByDescending(p => p.ReviewedAtUtc)
                .ToListAsync();

            var years = approvedPubs.Select(p => p.AcademicYear).Distinct().OrderByDescending(x => x).ToList();
            var resolvedYear = string.IsNullOrWhiteSpace(academicYear) ? years.FirstOrDefault() ?? "" : academicYear.Trim();

            var resolvedSem = string.IsNullOrWhiteSpace(semester)
                ? approvedPubs.FirstOrDefault(p => p.AcademicYear == resolvedYear)?.Semester ?? "I"
                : semester.Trim();

            var latestPub = approvedPubs
                .FirstOrDefault(p => p.AcademicYear == resolvedYear && p.Semester == resolvedSem);

            var programs = await _context.Departments
                .AsNoTracking()
                .Where(d => d.InstitutionId == inst.Id)
                .Select(d => d.Name)
                .Distinct()
                .OrderBy(n => n)
                .ToListAsync();

            var resolvedProgram = string.IsNullOrWhiteSpace(program) ? programs.FirstOrDefault() ?? "" : program.Trim();

            var sections = new List<ApiSectionSummaryDto>();
            if (latestPub != null)
            {
                var sectionIds = await _context.ScheduleMeetings
                    .AsNoTracking()
                    .Where(m => m.InstitutionId == inst.Id && m.SchedulePublicationId == latestPub.Id)
                    .Select(m => m.ScheduleGrid.SectionId)
                    .Distinct()
                    .ToListAsync();

                var secQuery = _context.Sections
                    .AsNoTracking()
                    .Include(s => s.Batch)
                        .ThenInclude(b => b.Department)
                    .Where(s => s.InstitutionId == inst.Id
                                && sectionIds.Contains(s.Id)
                                && (string.IsNullOrEmpty(resolvedProgram) || s.Batch.Department.Name == resolvedProgram));

                if (string.Equals(programType, "Regular", StringComparison.OrdinalIgnoreCase))
                    secQuery = secQuery.Where(s => !s.IsExtension);
                else if (string.Equals(programType, "Extension", StringComparison.OrdinalIgnoreCase))
                    secQuery = secQuery.Where(s => s.IsExtension);

                sections = await secQuery
                    .OrderBy(s => s.Batch.Name)
                    .ThenBy(s => s.Name)
                    .Select(s => new ApiSectionSummaryDto
                    {
                        SectionId = s.Id,
                        SectionName = s.Name,
                        BatchName = s.Batch.Name,
                        Department = s.Batch.Department.Name,
                        IsExtension = s.IsExtension
                    })
                    .ToListAsync();
            }

            return Ok(new ApiScheduleFiltersDto
            {
                InstitutionId = inst.Id,
                InstitutionCode = inst.Code,
                InstitutionName = inst.Name,
                AcademicYear = resolvedYear,
                Semester = resolvedSem,
                Program = resolvedProgram,
                AcademicYears = years,
                Programs = programs,
                Sections = sections
            });
        }

        /// <summary>
        /// Retrieves the published schedule meetings for a section in an active institution.
        /// </summary>
        [HttpGet("schedules/public")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ApiPublicScheduleDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ApiPublicScheduleDto>> GetPublicSchedule(
            [FromQuery] string? institutionCode = null,
            [FromQuery] int? institutionId = null,
            [FromQuery] int? sectionId = null,
            [FromQuery] string? academicYear = null,
            [FromQuery] string? semester = null)
        {
            var inst = await ResolvePublicInstitutionAsync(institutionCode, institutionId);
            if (inst == null)
                return NotFound(new { error = "Active institution not found." });

            HttpContext.Items[HttpTenantContext.OverrideInstitutionIdItemKey] = inst.Id;

            var pubQuery = _context.SchedulePublications
                .AsNoTracking()
                .Where(p => p.InstitutionId == inst.Id && p.Status == SchedulePublicationStatus.Approved);

            if (!string.IsNullOrWhiteSpace(academicYear))
                pubQuery = pubQuery.Where(p => p.AcademicYear == academicYear.Trim());
            if (!string.IsNullOrWhiteSpace(semester))
                pubQuery = pubQuery.Where(p => p.Semester == semester.Trim());

            var pub = await pubQuery
                .OrderByDescending(p => p.ReviewedAtUtc)
                .FirstOrDefaultAsync();

            if (pub == null)
                return NotFound(new { error = "No approved schedule publication found for the requested criteria." });

            var meetingsQuery = _context.ScheduleMeetings
                .AsNoTracking()
                .Include(m => m.Course)
                .Include(m => m.Room)
                .Include(m => m.Instructor)
                .Include(m => m.ScheduleGrid)
                    .ThenInclude(g => g.Section)
                        .ThenInclude(s => s.Batch)
                            .ThenInclude(b => b.Department)
                .Where(m => m.InstitutionId == inst.Id && m.SchedulePublicationId == pub.Id);

            if (sectionId.HasValue)
                meetingsQuery = meetingsQuery.Where(m => m.ScheduleGrid.SectionId == sectionId.Value);

            var meetings = await meetingsQuery
                .OrderBy(m => m.ScheduleGrid.SectionId)
                .ThenBy(m => m.DayOfWeek)
                .ThenBy(m => m.SlotStart)
                .Take(500)
                .Select(m => new ApiScheduleMeetingDto
                {
                    MeetingId = m.Id,
                    SectionId = m.ScheduleGrid.SectionId,
                    SectionName = m.ScheduleGrid.Section.Name,
                    Department = m.ScheduleGrid.Section.Batch.Department.Name,
                    IsExtension = m.ScheduleGrid.Section.IsExtension,
                    CourseCode = m.Course != null ? m.Course.Code : "",
                    CourseName = m.Course != null ? m.Course.Name : "",
                    RoomName = m.Room != null ? m.Room.Name : null,
                    InstructorName = m.Instructor != null ? (m.Instructor.FirstName + " " + m.Instructor.LastName).Trim() : null,
                    DayOfWeek = m.DayOfWeek,
                    SlotStart = m.SlotStart,
                    SlotLength = m.SlotLength
                })
                .ToListAsync();

            return Ok(new ApiPublicScheduleDto
            {
                InstitutionId = inst.Id,
                InstitutionCode = inst.Code,
                InstitutionName = inst.Name,
                PublicationId = pub.Id,
                AcademicYear = pub.AcademicYear,
                Semester = pub.Semester,
                PublishedAtUtc = pub.ReviewedAtUtc,
                Meetings = meetings
            });
        }

        /// <summary>
        /// Checks the status of an asynchronous background schedule generation job for the current tenant.
        /// </summary>
        [HttpGet("schedules/jobs/{jobId:guid}")]
        [Authorize(Roles = "ProgramOfficer,Admin")]
        [ProducesResponseType(typeof(ApiScheduleJobDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public ActionResult<ApiScheduleJobDto> GetJobStatus(Guid jobId)
        {
            var instId = _tenantContext.CurrentInstitutionId ?? 0;
            if (instId <= 0) return Forbid();

            var job = _jobStore.Get(jobId, instId);
            if (job == null) return NotFound(new { error = "Job not found for current institution." });

            return Ok(MapJob(job));
        }

        /// <summary>
        /// Runs the built-in large-scale CSP solver benchmark suite and returns timing and zero-conflict validation metrics.
        /// </summary>
        [HttpGet("benchmarks/solver")]
        [Authorize(Roles = "Admin,ProgramOfficer")]
        [ProducesResponseType(typeof(IEnumerable<SolverBenchmarkScenarioResult>), StatusCodes.Status200OK)]
        public async Task<ActionResult<IEnumerable<SolverBenchmarkScenarioResult>>> RunSolverBenchmark()
        {
            var results = await SolverBenchmarkRunner.RunStandardSuiteAsync(HttpContext.RequestAborted);
            return Ok(results);
        }

        private async Task<Institution?> ResolvePublicInstitutionAsync(string? institutionCode, int? institutionId)
        {
            if (institutionId.HasValue)
                return await _context.Institutions.AsNoTracking().FirstOrDefaultAsync(i => i.Id == institutionId.Value && i.IsActive);

            if (!string.IsNullOrWhiteSpace(institutionCode))
            {
                var norm = institutionCode.Trim().ToUpperInvariant();
                return await _context.Institutions.AsNoTracking().FirstOrDefaultAsync(i => i.Code == norm && i.IsActive);
            }

            if (_tenantContext.CurrentInstitutionId.HasValue)
            {
                return await _context.Institutions.AsNoTracking().FirstOrDefaultAsync(i => i.Id == _tenantContext.CurrentInstitutionId.Value && i.IsActive);
            }

            return await _context.Institutions.AsNoTracking().Where(i => i.IsActive).OrderBy(i => i.Id).FirstOrDefaultAsync();
        }

        private static ApiScheduleJobDto MapJob(ScheduleGenerationJob job) => new()
        {
            JobId = job.JobId,
            InstitutionId = job.InstitutionId,
            AcademicYear = job.AcademicYear,
            Semester = job.Semester,
            Status = job.Status.ToString(),
            QueuedAtUtc = job.QueuedAtUtc,
            StartedAtUtc = job.StartedAtUtc,
            CompletedAtUtc = job.CompletedAtUtc,
            PublicationId = job.PublicationId,
            MeetingsCreated = job.MeetingsCreated,
            AssignmentsScheduled = job.AssignmentsScheduled,
            TotalAssignments = job.TotalAssignments,
            DurationMs = job.DurationMs,
            SolverStatus = job.SolverStatus,
            Message = job.Message,
            Error = job.Error
        };
    }

    public class ApiInstitutionDto
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public class ApiSectionSummaryDto
    {
        public int SectionId { get; set; }
        public string SectionName { get; set; } = "";
        public string BatchName { get; set; } = "";
        public string Department { get; set; } = "";
        public bool IsExtension { get; set; }
    }

    public class ApiScheduleFiltersDto
    {
        public int InstitutionId { get; set; }
        public string InstitutionCode { get; set; } = "";
        public string InstitutionName { get; set; } = "";
        public string AcademicYear { get; set; } = "";
        public string Semester { get; set; } = "";
        public string Program { get; set; } = "";
        public List<string> AcademicYears { get; set; } = new();
        public List<string> Programs { get; set; } = new();
        public List<ApiSectionSummaryDto> Sections { get; set; } = new();
    }

    public class ApiScheduleMeetingDto
    {
        public int MeetingId { get; set; }
        public int SectionId { get; set; }
        public string SectionName { get; set; } = "";
        public string Department { get; set; } = "";
        public bool IsExtension { get; set; }
        public string CourseCode { get; set; } = "";
        public string CourseName { get; set; } = "";
        public string? RoomName { get; set; }
        public string? InstructorName { get; set; }
        public int DayOfWeek { get; set; }
        public int SlotStart { get; set; }
        public int SlotLength { get; set; }
    }

    public class ApiPublicScheduleDto
    {
        public int InstitutionId { get; set; }
        public string InstitutionCode { get; set; } = "";
        public string InstitutionName { get; set; } = "";
        public int PublicationId { get; set; }
        public string AcademicYear { get; set; } = "";
        public string Semester { get; set; } = "";
        public DateTime? PublishedAtUtc { get; set; }
        public List<ApiScheduleMeetingDto> Meetings { get; set; } = new();
    }

    public class ApiScheduleJobDto
    {
        public Guid JobId { get; set; }
        public int InstitutionId { get; set; }
        public string AcademicYear { get; set; } = "";
        public string Semester { get; set; } = "";
        public string Status { get; set; } = "";
        public DateTime QueuedAtUtc { get; set; }
        public DateTime? StartedAtUtc { get; set; }
        public DateTime? CompletedAtUtc { get; set; }
        public int? PublicationId { get; set; }
        public int MeetingsCreated { get; set; }
        public int AssignmentsScheduled { get; set; }
        public int TotalAssignments { get; set; }
        public double DurationMs { get; set; }
        public string? SolverStatus { get; set; }
        public string? Message { get; set; }
        public string? Error { get; set; }
    }
}
