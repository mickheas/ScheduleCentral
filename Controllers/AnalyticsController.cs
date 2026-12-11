using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using ScheduleCentral.Models.ViewModels;
using System.Security.Claims;
using System.Text.Json;
using ScheduleCentral.Services;

namespace ScheduleCentral.Controllers
{
    [Authorize(Roles = "ProgramOfficer,Department,TopManagement,Instructor,Admin,Student")]
    public class AnalyticsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITenantContext _tenantContext;

        public AnalyticsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, ITenantContext tenantContext)
        {
            _context = context;
            _userManager = userManager;
            _tenantContext = tenantContext;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? academicYear, string? semester)
        {
            var (activeYear, activeSemester) = await GetActiveAcademicYearSemesterAsync();
            academicYear = string.IsNullOrWhiteSpace(academicYear) ? activeYear : academicYear.Trim();
            semester = string.IsNullOrWhiteSpace(semester) ? activeSemester : semester.Trim();

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = userId != null ? await _userManager.FindByIdAsync(userId) : null;

            IList<string> roles = user != null
                ? await _userManager.GetRolesAsync(user)
                : User.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct().ToList();

            string PickRole(params string[] ordered)
            {
                foreach (var r in ordered)
                {
                    if (roles.Any(x => string.Equals(x, r, StringComparison.OrdinalIgnoreCase)))
                        return r;
                }
                return roles.FirstOrDefault() ?? "User";
            }

            var primaryRole = PickRole("Admin", "TopManagement", "ProgramOfficer", "Department", "Instructor", "Student");
            var isAdmin = string.Equals(primaryRole, "Admin", StringComparison.OrdinalIgnoreCase);
            var isTopMgmt = string.Equals(primaryRole, "TopManagement", StringComparison.OrdinalIgnoreCase);
            var isPO = string.Equals(primaryRole, "ProgramOfficer", StringComparison.OrdinalIgnoreCase);
            var isDepartment = string.Equals(primaryRole, "Department", StringComparison.OrdinalIgnoreCase);
            var isInstructor = string.Equals(primaryRole, "Instructor", StringComparison.OrdinalIgnoreCase);
            var isStudent = string.Equals(primaryRole, "Student", StringComparison.OrdinalIgnoreCase);

            string? deptScope = null;
            if (isDepartment)
            {
                deptScope = !string.IsNullOrWhiteSpace(user?.Department)
                    ? user.Department.Trim()
                    : (userId != null
                        ? await _context.Departments.AsNoTracking()
                            .Where(d => d.HeadId == userId)
                            .Select(d => d.Name)
                            .FirstOrDefaultAsync()
                        : null);
            }

            var vm = new AnalyticsDashboardViewModel
            {
                AcademicYear = academicYear,
                Semester = semester,
                PrimaryRole = primaryRole,
                ScopeDepartment = deptScope,
                MyAvailableHours = user?.AvailableHours ?? 0
            };

            vm.AcademicYears = await _context.SchedulePublications
                .AsNoTracking()
                .Select(p => p.AcademicYear)
                .Distinct()
                .OrderByDescending(x => x)
                .ToListAsync();

            vm.Semesters = await _context.SchedulePublications
                .AsNoTracking()
                .Where(p => p.AcademicYear == academicYear)
                .Select(p => p.Semester)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync();

            var approvedPubIds = await _context.SchedulePublications
                .AsNoTracking()
                .Where(p => p.AcademicYear == academicYear
                            && p.Semester == semester
                            && p.Status == SchedulePublicationStatus.Approved)
                .Select(p => p.Id)
                .ToListAsync();

            vm.ApprovedPublicationsCount = approvedPubIds.Count;
            vm.PendingScheduleApprovals = await _context.SchedulePublications
                .AsNoTracking()
                .CountAsync(p => p.AcademicYear == academicYear
                                 && p.Semester == semester
                                 && p.Status == SchedulePublicationStatus.Submitted);

            vm.DepartmentsCount = await _context.Departments.AsNoTracking().CountAsync();

            // Offerings (not applicable to Student or Instructor views)
            if (!isStudent && !isInstructor)
            {
                IQueryable<CourseOffering> offeringsQuery = _context.CourseOfferings
                    .AsNoTracking()
                    .Where(o => o.AcademicYear == academicYear && o.Semester == semester);

                if (isDepartment && !string.IsNullOrWhiteSpace(deptScope))
                {
                    offeringsQuery = offeringsQuery.Where(o => o.Department == deptScope);
                }

                var offerings = await offeringsQuery.ToListAsync();

                vm.TotalOfferings = offerings.Count;
                vm.ApprovedOfferings = offerings.Count(o => o.Status == OfferingStatus.Approved);
                vm.RejectedOfferings = offerings.Count(o => o.Status == OfferingStatus.Rejected);
                vm.SubmittedOfferings = offerings.Count(o => o.Status == OfferingStatus.Submitted);
                vm.DraftOfferings = offerings.Count(o => o.Status == OfferingStatus.Draft || o.Status == OfferingStatus.Creation);

                var reviewedCount = vm.ApprovedOfferings + vm.RejectedOfferings;
                vm.RejectionRatePercent = reviewedCount == 0 ? 0 : (double)vm.RejectedOfferings / reviewedCount * 100.0;

                vm.OfferingsStatusLabelsJson = JsonSerializer.Serialize(new[] { "Approved", "Rejected", "Submitted", "Draft" });
                vm.OfferingsStatusDataJson = JsonSerializer.Serialize(new[] { vm.ApprovedOfferings, vm.RejectedOfferings, vm.SubmittedOfferings, vm.DraftOfferings });
            }

            // Meetings query (scoped per role)
            IQueryable<ScheduleMeeting> meetingsQuery = _context.ScheduleMeetings
                .AsNoTracking()
                .Include(m => m.Course)
                .Include(m => m.Instructor)
                .Include(m => m.Room)
                    .ThenInclude(r => r!.RoomType)
                .Include(m => m.ScheduleGrid)
                    .ThenInclude(g => g.Section)
                        .ThenInclude(s => s.Batch)
                            .ThenInclude(b => b.Department)
                .Where(m => m.SchedulePublicationId.HasValue
                            && approvedPubIds.Contains(m.SchedulePublicationId.Value));

            if (isDepartment && !string.IsNullOrWhiteSpace(deptScope))
            {
                meetingsQuery = meetingsQuery.Where(m => m.ScheduleGrid.Section.Batch.Department.Name == deptScope);
            }
            else if (isInstructor && userId != null)
            {
                meetingsQuery = meetingsQuery.Where(m => m.InstructorId == userId);
            }

            var meetings = await meetingsQuery.ToListAsync();

            vm.TotalMeetings = meetings.Count;
            vm.PublishedSectionsCount = meetings.Select(m => m.ScheduleGrid.SectionId).Distinct().Count();
            vm.RoomsUsed = meetings.Where(m => m.RoomId.HasValue).Select(m => m.RoomId!.Value).Distinct().Count();
            vm.InstructorsUsed = meetings.Where(m => m.InstructorId != null).Select(m => m.InstructorId!).Distinct().Count();

            var occupiedRoomSlots = meetings.Where(m => m.RoomId.HasValue).Sum(m => m.SlotLength);
            var roomCapacitySlots = vm.RoomsUsed * 70;
            vm.RoomUtilizationPercent = roomCapacitySlots == 0 ? 0 : (double)occupiedRoomSlots / roomCapacitySlots * 100.0;

            // Change logs (not applicable to Student)
            if (!isStudent)
            {
                IQueryable<ScheduleChangeLog> logsBase = from l in _context.ScheduleChangeLogs.AsNoTracking()
                                                        join p in _context.SchedulePublications.AsNoTracking() on l.PublicationId equals p.Id
                                                        where p.AcademicYear == academicYear
                                                              && p.Semester == semester
                                                              && (p.Status == SchedulePublicationStatus.Approved || p.Status == SchedulePublicationStatus.Rejected)
                                                        select l;

                if (isDepartment && !string.IsNullOrWhiteSpace(deptScope))
                {
                    logsBase = from l in logsBase
                               join s in _context.Sections.AsNoTracking() on l.SectionId equals s.Id
                               join b in _context.Batches.AsNoTracking() on s.BatchId equals b.Id
                               join d in _context.Departments.AsNoTracking() on b.DepartmentId equals d.Id
                               where d.Name == deptScope
                               select l;
                }
                else if (isInstructor && userId != null)
                {
                    logsBase = logsBase.Where(l => l.InstructorId == userId);
                }

                var logs = await logsBase.ToListAsync();
                vm.ScheduleChanges = logs.Count;
                vm.ChangesPerMeeting = vm.TotalMeetings == 0 ? 0 : (double)vm.ScheduleChanges / vm.TotalMeetings;

                var changesByDay = logs
                    .GroupBy(l => l.ChangedAtUtc.Date)
                    .OrderBy(g => g.Key)
                    .TakeLast(14)
                    .ToList();

                vm.ChangesOverTimeLabelsJson = JsonSerializer.Serialize(changesByDay.Select(g => g.Key.ToString("MM-dd")).ToList());
                vm.ChangesOverTimeDataJson = JsonSerializer.Serialize(changesByDay.Select(g => g.Count()).ToList());
            }

            // Top rooms (used by Admin, TopManagement, ProgramOfficer, Department, Instructor)
            var roomNames = await _context.Rooms.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name);
            var topRooms = meetings
                .Where(m => m.RoomId.HasValue)
                .GroupBy(m => m.RoomId!.Value)
                .Select(g => new { RoomId = g.Key, Slots = g.Sum(x => x.SlotLength) })
                .OrderByDescending(x => x.Slots)
                .Take(7)
                .ToList();

            vm.TopRoomsLabelsJson = JsonSerializer.Serialize(topRooms.Select(x => roomNames.TryGetValue(x.RoomId, out var name) ? name : $"Room {x.RoomId}").ToList());
            vm.TopRoomsDataJson = JsonSerializer.Serialize(topRooms.Select(x => x.Slots).ToList());

            // Meetings by day of week (used by Instructor, Department, Student)
            var meetingsByDay = meetings
                .GroupBy(m => m.DayOfWeek)
                .OrderBy(g => g.Key)
                .ToList();

            vm.MeetingsByDayLabelsJson = JsonSerializer.Serialize(meetingsByDay.Select(g => DayLabel(g.Key)).ToList());
            vm.MeetingsByDayDataJson = JsonSerializer.Serialize(meetingsByDay.Select(g => g.Sum(x => x.SlotLength)).ToList());

            // Role-specific enrichments
            if (isInstructor)
            {
                vm.MyMeetings = vm.TotalMeetings;
                vm.MyScheduledSlots = meetings.Sum(m => m.SlotLength);
                vm.MyLoadUtilizationPercent = vm.MyAvailableHours == 0 ? 0 : (double)vm.MyScheduledSlots / vm.MyAvailableHours * 100.0;

                if (userId != null)
                {
                    vm.MySwapRequestsCount = await _context.ScheduleSwapRequests
                        .AsNoTracking()
                        .CountAsync(r => r.RequesterInstructorId == userId || r.PeerInstructorId == userId);
                }

                var byCourse = meetings
                    .GroupBy(m => m.Course != null ? m.Course.Code : $"Course {m.CourseId}")
                    .Select(g => new { Course = g.Key, Slots = g.Sum(x => x.SlotLength) })
                    .OrderByDescending(x => x.Slots)
                    .ToList();

                vm.InstructorCoursesLabelsJson = JsonSerializer.Serialize(byCourse.Select(x => x.Course).ToList());
                vm.InstructorCoursesDataJson = JsonSerializer.Serialize(byCourse.Select(x => x.Slots).ToList());
            }
            else if (isStudent)
            {
                var byDept = meetings
                    .GroupBy(m => m.ScheduleGrid.Section.Batch.Department.Name)
                    .OrderByDescending(g => g.Sum(x => x.SlotLength))
                    .Take(7)
                    .ToList();

                vm.MeetingsByDepartmentLabelsJson = JsonSerializer.Serialize(byDept.Select(g => g.Key).ToList());
                vm.MeetingsByDepartmentDataJson = JsonSerializer.Serialize(byDept.Select(g => g.Sum(x => x.SlotLength)).ToList());

                var byRoomType = meetings
                    .Where(m => m.Room?.RoomType != null)
                    .GroupBy(m => m.Room!.RoomType!.Name)
                    .Select(g => new { Name = g.Key, Slots = g.Sum(x => x.SlotLength) })
                    .OrderByDescending(x => x.Slots)
                    .ToList();

                vm.RoomTypesLabelsJson = JsonSerializer.Serialize(byRoomType.Select(x => x.Name).ToList());
                vm.RoomTypesDataJson = JsonSerializer.Serialize(byRoomType.Select(x => x.Slots).ToList());

                var regCount = meetings.Where(m => !m.ScheduleGrid.Section.IsExtension).Select(m => m.ScheduleGrid.SectionId).Distinct().Count();
                var extCount = meetings.Where(m => m.ScheduleGrid.Section.IsExtension).Select(m => m.ScheduleGrid.SectionId).Distinct().Count();
                vm.ProgramSplitLabelsJson = JsonSerializer.Serialize(new[] { "Regular", "Extension" });
                vm.ProgramSplitDataJson = JsonSerializer.Serialize(new[] { regCount, extCount });
            }
            else if (isDepartment)
            {
                if (!string.IsNullOrWhiteSpace(deptScope))
                {
                    vm.DepartmentTotalCourses = await _context.Courses
                        .AsNoTracking()
                        .CountAsync(c => c.Department == deptScope);

                    var instId = _tenantContext.CurrentInstitutionId ?? -1;
                    var allInstructors = await _userManager.GetUsersInRoleAsync("Instructor");
                    vm.DepartmentTotalInstructors = allInstructors.Count(i =>
                        i.InstitutionId == instId &&
                        string.Equals(i.Department?.Trim(), deptScope, StringComparison.OrdinalIgnoreCase));

                    if (meetings.Count > 0)
                    {
                        var workload = meetings
                            .Where(m => m.Instructor != null)
                            .GroupBy(m => m.Instructor!.FullName)
                            .Select(g => new { Name = g.Key, Hours = g.Sum(x => x.SlotLength) })
                            .OrderByDescending(x => x.Hours)
                            .Take(7)
                            .ToList();

                        vm.InstructorWorkloadLabelsJson = JsonSerializer.Serialize(workload.Select(x => x.Name).ToList());
                        vm.InstructorWorkloadDataJson = JsonSerializer.Serialize(workload.Select(x => x.Hours).ToList());
                    }
                    else
                    {
                        var offeringWorkload = await _context.CourseOfferingSections
                            .AsNoTracking()
                            .Include(s => s.CourseOffering)
                            .Include(s => s.Instructor)
                            .Include(s => s.Course)
                            .Where(s => s.CourseOffering != null
                                        && s.CourseOffering.Department == deptScope
                                        && s.CourseOffering.AcademicYear == academicYear
                                        && s.CourseOffering.Semester == semester
                                        && s.InstructorId != null)
                            .ToListAsync();

                        var workload = offeringWorkload
                            .GroupBy(s => s.Instructor?.FullName ?? "Instructor")
                            .Select(g => new
                            {
                                Name = g.Key,
                                Hours = g.Sum(x => x.AssignedContactHours > 0 ? x.AssignedContactHours : (x.Course?.ContactHours ?? 0))
                            })
                            .OrderByDescending(x => x.Hours)
                            .Take(7)
                            .ToList();

                        vm.InstructorWorkloadLabelsJson = JsonSerializer.Serialize(workload.Select(x => x.Name).ToList());
                        vm.InstructorWorkloadDataJson = JsonSerializer.Serialize(workload.Select(x => x.Hours).ToList());
                    }
                }
            }
            else
            {
                // Admin, ProgramOfficer, TopManagement: department meeting volume
                var byDept = meetings
                    .GroupBy(m => m.ScheduleGrid.Section.Batch.Department.Name)
                    .OrderByDescending(g => g.Sum(x => x.SlotLength))
                    .Take(7)
                    .ToList();

                vm.MeetingsByDepartmentLabelsJson = JsonSerializer.Serialize(byDept.Select(g => g.Key).ToList());
                vm.MeetingsByDepartmentDataJson = JsonSerializer.Serialize(byDept.Select(g => g.Sum(x => x.SlotLength)).ToList());

                if (isPO)
                {
                    vm.TotalSwapRequests = await _context.ScheduleSwapRequests.AsNoTracking().CountAsync();
                    var poSwapStatuses = new[]
                    {
                        ScheduleSwapRequestStatus.PendingProgramOfficerReview,
                        ScheduleSwapRequestStatus.PendingFinalProgramOfficerApproval
                    };
                    vm.PendingSwapRequests = await _context.ScheduleSwapRequests
                        .AsNoTracking()
                        .CountAsync(r => poSwapStatuses.Contains(r.Status));
                }

                if (isAdmin)
                {
                    var instId = _tenantContext.CurrentInstitutionId ?? -1;
                    vm.TotalUsers = await _userManager.Users.CountAsync(u => u.InstitutionId == instId);
                    vm.PendingUserApprovals = await _userManager.Users.CountAsync(u => u.InstitutionId == instId && !u.IsApproved);

                    var roleOrder = new[] { "Admin", "ProgramOfficer", "Department", "Instructor", "TopManagement", "Student" };
                    var roleLabels = new List<string>();
                    var roleCounts = new List<int>();
                    foreach (var rName in roleOrder)
                    {
                        var inRole = await _userManager.GetUsersInRoleAsync(rName);
                        roleLabels.Add(rName);
                        roleCounts.Add(inRole.Count(u => u.InstitutionId == instId));
                    }

                    vm.UserRolesLabelsJson = JsonSerializer.Serialize(roleLabels);
                    vm.UserRolesDataJson = JsonSerializer.Serialize(roleCounts);
                }
            }

            BuildPresentation(vm);

            return View(vm);
        }

        private static List<string> ParseLabels(string json) =>
            JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();

        private static List<int> ParseData(string json) =>
            JsonSerializer.Deserialize<List<int>>(json) ?? new List<int>();

        private static void BuildPresentation(AnalyticsDashboardViewModel vm)
        {
            const string clrIndigo = "#6366f1";
            const string clrEmerald = "#10b981";
            const string clrAmber = "#f59e0b";
            const string clrCyan = "#06b6d4";
            const string bgIndigo = "rgba(99, 102, 241, 0.1)";
            const string bgEmerald = "rgba(16, 185, 129, 0.1)";
            const string bgAmber = "rgba(245, 158, 11, 0.1)";
            const string bgCyan = "rgba(6, 182, 212, 0.1)";

            var role = vm.PrimaryRole ?? "User";
            vm.Heading = role switch
            {
                "Admin" => "System Administration Analytics",
                "TopManagement" => "Executive & Institutional Analytics",
                "ProgramOfficer" => "Scheduling Operations Analytics",
                "Department" => "Department Analytics",
                "Instructor" => "Instructor Teaching Analytics",
                "Student" => "Academic Schedule Overview",
                _ => "Analytics Dashboard"
            };

            var statusColors = new[] { "#10b981", "#ef4444", "#06b6d4", "#94a3b8" };

            if (string.Equals(role, "Student", StringComparison.OrdinalIgnoreCase))
            {
                vm.KpiCards = new List<AnalyticsKpiCard>
                {
                    new() { Title = "Published Sections", Value = vm.PublishedSectionsCount.ToString(), Subtitle = "Timetables available", Icon = "bi-diagram-3", AccentColor = clrIndigo, BadgeBgRgba = bgIndigo },
                    new() { Title = "Scheduled Classes", Value = vm.TotalMeetings.ToString(), Subtitle = "Weekly sessions", Icon = "bi-calendar-week", AccentColor = clrEmerald, BadgeBgRgba = bgEmerald },
                    new() { Title = "Departments", Value = vm.DepartmentsCount.ToString(), Subtitle = "Academic programs", Icon = "bi-building", AccentColor = clrAmber, BadgeBgRgba = bgAmber },
                    new() { Title = "Campus Rooms", Value = vm.RoomsUsed.ToString(), Subtitle = "Active classrooms & labs", Icon = "bi-door-open", AccentColor = clrCyan, BadgeBgRgba = bgCyan }
                };
                vm.Charts = new List<AnalyticsChartConfig>
                {
                    new() { CanvasId = "chartSlot1", Title = "Weekly Campus Schedule Density", Type = "bar", SeriesLabel = "Slots", Labels = ParseLabels(vm.MeetingsByDayLabelsJson), Data = ParseData(vm.MeetingsByDayDataJson), ColorStart = "#818cf8", ColorEnd = "#4f46e5", EmptyMessage = "No published classes for this term yet." },
                    new() { CanvasId = "chartSlot2", Title = "Classes by Department", Type = "bar", SeriesLabel = "Slots", Labels = ParseLabels(vm.MeetingsByDepartmentLabelsJson), Data = ParseData(vm.MeetingsByDepartmentDataJson), ColorStart = "#34d399", ColorEnd = "#059669", EmptyMessage = "No department schedules published yet." },
                    new() { CanvasId = "chartSlot3", Title = "Room Types Used", Type = "doughnut", Labels = ParseLabels(vm.RoomTypesLabelsJson), Data = ParseData(vm.RoomTypesDataJson), EmptyMessage = "No room type usage available yet." },
                    new() { CanvasId = "chartSlot4", Title = "Program Mode Split (Regular vs Extension)", Type = "doughnut", Labels = ParseLabels(vm.ProgramSplitLabelsJson), Data = ParseData(vm.ProgramSplitDataJson), Colors = new[] { "#6366f1", "#f59e0b" }, EmptyMessage = "No Regular or Extension sections published yet." }
                };
            }
            else if (string.Equals(role, "Instructor", StringComparison.OrdinalIgnoreCase))
            {
                vm.KpiCards = new List<AnalyticsKpiCard>
                {
                    new() { Title = "My Classes", Value = vm.MyMeetings.ToString(), Subtitle = "Weekly scheduled sessions", Icon = "bi-calendar3", AccentColor = clrIndigo, BadgeBgRgba = bgIndigo },
                    new() { Title = "Scheduled Slots", Value = vm.MyScheduledSlots.ToString(), Subtitle = $"Of {vm.MyAvailableHours} available hrs", Icon = "bi-clock-history", AccentColor = clrEmerald, BadgeBgRgba = bgEmerald },
                    new() { Title = "Load Utilization", Value = $"{vm.MyLoadUtilizationPercent:0.0}%", Subtitle = "Teaching capacity used", Icon = "bi-speedometer2", AccentColor = clrAmber, BadgeBgRgba = bgAmber },
                    new() { Title = "Swap Requests", Value = vm.MySwapRequestsCount.ToString(), Subtitle = "Requests involving you", Icon = "bi-arrow-left-right", AccentColor = clrCyan, BadgeBgRgba = bgCyan }
                };
                vm.Charts = new List<AnalyticsChartConfig>
                {
                    new() { CanvasId = "chartSlot1", Title = "My Weekly Teaching Load", Type = "bar", SeriesLabel = "Slots", Labels = ParseLabels(vm.MeetingsByDayLabelsJson), Data = ParseData(vm.MeetingsByDayDataJson), ColorStart = "#818cf8", ColorEnd = "#4f46e5", EmptyMessage = "No published weekly classes assigned to you for this term yet." },
                    new() { CanvasId = "chartSlot2", Title = "My Courses Distribution", Type = "doughnut", Labels = ParseLabels(vm.InstructorCoursesLabelsJson), Data = ParseData(vm.InstructorCoursesDataJson), EmptyMessage = "No course meetings assigned to you yet." },
                    new() { CanvasId = "chartSlot3", Title = "My Assigned Rooms", Type = "bar", SeriesLabel = "Slots", Labels = ParseLabels(vm.TopRoomsLabelsJson), Data = ParseData(vm.TopRoomsDataJson), ColorStart = "#34d399", ColorEnd = "#059669", EmptyMessage = "No room assignments published yet." },
                    new() { CanvasId = "chartSlot4", Title = "My Schedule Changes (14 Days)", Type = "line", SeriesLabel = "Changes", Labels = ParseLabels(vm.ChangesOverTimeLabelsJson), Data = ParseData(vm.ChangesOverTimeDataJson), EmptyMessage = "No schedule changes recorded for your classes." }
                };
            }
            else if (string.Equals(role, "Department", StringComparison.OrdinalIgnoreCase))
            {
                vm.KpiCards = new List<AnalyticsKpiCard>
                {
                    new() { Title = "Dept Offerings", Value = vm.TotalOfferings.ToString(), Subtitle = $"{vm.ApprovedOfferings} approved · {vm.DepartmentTotalCourses} courses", Icon = "bi-journal-bookmark", AccentColor = clrIndigo, BadgeBgRgba = bgIndigo },
                    new() { Title = "Dept Faculty", Value = vm.DepartmentTotalInstructors.ToString(), Subtitle = $"{vm.InstructorsUsed} actively scheduled", Icon = "bi-people", AccentColor = clrEmerald, BadgeBgRgba = bgEmerald },
                    new() { Title = "Rejection Rate", Value = $"{vm.RejectionRatePercent:0.0}%", Subtitle = "Of reviewed offerings", Icon = "bi-x-circle", AccentColor = clrAmber, BadgeBgRgba = bgAmber },
                    new() { Title = "Dept Meetings", Value = vm.TotalMeetings.ToString(), Subtitle = $"Across {vm.RoomsUsed} rooms", Icon = "bi-calendar-check", AccentColor = clrCyan, BadgeBgRgba = bgCyan }
                };
                vm.Charts = new List<AnalyticsChartConfig>
                {
                    new() { CanvasId = "chartSlot1", Title = "Department Offerings Status", Type = "doughnut", Labels = ParseLabels(vm.OfferingsStatusLabelsJson), Data = ParseData(vm.OfferingsStatusDataJson), Colors = statusColors, EmptyMessage = "No department offerings found for this term." },
                    new() { CanvasId = "chartSlot2", Title = "Department Instructor Workload (Hours)", Type = "bar", SeriesLabel = "Hours", Labels = ParseLabels(vm.InstructorWorkloadLabelsJson), Data = ParseData(vm.InstructorWorkloadDataJson), ColorStart = "#fbbf24", ColorEnd = "#d97706", EmptyMessage = "No instructor workload data available for this term." },
                    new() { CanvasId = "chartSlot3", Title = "Department Weekly Schedule", Type = "bar", SeriesLabel = "Slots", Labels = ParseLabels(vm.MeetingsByDayLabelsJson), Data = ParseData(vm.MeetingsByDayDataJson), ColorStart = "#818cf8", ColorEnd = "#4f46e5", EmptyMessage = "No published department classes for this term yet." },
                    new() { CanvasId = "chartSlot4", Title = "Rooms Used by Department", Type = "bar", SeriesLabel = "Slots", Labels = ParseLabels(vm.TopRoomsLabelsJson), Data = ParseData(vm.TopRoomsDataJson), ColorStart = "#34d399", ColorEnd = "#059669", EmptyMessage = "No room utilization data for this term yet." }
                };
            }
            else if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                vm.KpiCards = new List<AnalyticsKpiCard>
                {
                    new() { Title = "Registered Users", Value = vm.TotalUsers.ToString(), Subtitle = $"Across {vm.DepartmentsCount} departments", Icon = "bi-people-fill", AccentColor = clrIndigo, BadgeBgRgba = bgIndigo },
                    new() { Title = "Pending Approvals", Value = vm.PendingUserApprovals.ToString(), Subtitle = "Accounts awaiting activation", Icon = "bi-person-exclamation", AccentColor = clrAmber, BadgeBgRgba = bgAmber },
                    new() { Title = "Room Utilization", Value = $"{vm.RoomUtilizationPercent:0.0}%", Subtitle = $"{vm.RoomsUsed} active rooms", Icon = "bi-building", AccentColor = clrEmerald, BadgeBgRgba = bgEmerald },
                    new() { Title = "System Changes", Value = vm.ScheduleChanges.ToString(), Subtitle = "Audited schedule edits", Icon = "bi-activity", AccentColor = clrCyan, BadgeBgRgba = bgCyan }
                };
                vm.Charts = new List<AnalyticsChartConfig>
                {
                    new() { CanvasId = "chartSlot1", Title = "Users by Role", Type = "doughnut", Labels = ParseLabels(vm.UserRolesLabelsJson), Data = ParseData(vm.UserRolesDataJson), EmptyMessage = "No users registered." },
                    new() { CanvasId = "chartSlot2", Title = "Offerings Status", Type = "doughnut", Labels = ParseLabels(vm.OfferingsStatusLabelsJson), Data = ParseData(vm.OfferingsStatusDataJson), Colors = statusColors, EmptyMessage = "No offerings found for this term." },
                    new() { CanvasId = "chartSlot3", Title = "Top Utilized Rooms", Type = "bar", SeriesLabel = "Slots", Labels = ParseLabels(vm.TopRoomsLabelsJson), Data = ParseData(vm.TopRoomsDataJson), ColorStart = "#34d399", ColorEnd = "#059669", EmptyMessage = "No published room schedules for this term yet." },
                    new() { CanvasId = "chartSlot4", Title = "Schedule Activity Trend (14 Days)", Type = "line", SeriesLabel = "Changes", Labels = ParseLabels(vm.ChangesOverTimeLabelsJson), Data = ParseData(vm.ChangesOverTimeDataJson), EmptyMessage = "No schedule change activity in the last 14 days." }
                };
            }
            else if (string.Equals(role, "TopManagement", StringComparison.OrdinalIgnoreCase))
            {
                vm.KpiCards = new List<AnalyticsKpiCard>
                {
                    new() { Title = "Campus Utilization", Value = $"{vm.RoomUtilizationPercent:0.0}%", Subtitle = $"{vm.RoomsUsed} rooms · {vm.ApprovedPublicationsCount} pubs", Icon = "bi-building-check", AccentColor = clrIndigo, BadgeBgRgba = bgIndigo },
                    new() { Title = "Sign-Off Queue", Value = vm.PendingScheduleApprovals.ToString(), Subtitle = "Pending schedule approvals", Icon = "bi-clipboard-check", AccentColor = clrEmerald, BadgeBgRgba = bgEmerald },
                    new() { Title = "Offering Rejections", Value = $"{vm.RejectionRatePercent:0.0}%", Subtitle = $"Across {vm.TotalOfferings} offerings", Icon = "bi-x-circle", AccentColor = clrAmber, BadgeBgRgba = bgAmber },
                    new() { Title = "Schedule Stability", Value = $"{vm.ChangesPerMeeting:0.00}", Subtitle = "Audit changes / meeting", Icon = "bi-shield-check", AccentColor = clrCyan, BadgeBgRgba = bgCyan }
                };
                vm.Charts = BuildManagementCharts(vm, statusColors, "Audit & Change Trend (14 Days)");
            }
            else
            {
                vm.KpiCards = new List<AnalyticsKpiCard>
                {
                    new() { Title = "Room Utilization", Value = $"{vm.RoomUtilizationPercent:0.0}%", Subtitle = $"{vm.RoomsUsed} active rooms", Icon = "bi-building", AccentColor = clrIndigo, BadgeBgRgba = bgIndigo },
                    new() { Title = "Approved Offerings", Value = $"{vm.ApprovedOfferings} / {vm.TotalOfferings}", Subtitle = $"{vm.SubmittedOfferings} awaiting review", Icon = "bi-check2-circle", AccentColor = clrEmerald, BadgeBgRgba = bgEmerald },
                    new() { Title = "Swap Requests", Value = vm.PendingSwapRequests.ToString(), Subtitle = $"{vm.TotalSwapRequests} total submitted", Icon = "bi-arrow-left-right", AccentColor = clrAmber, BadgeBgRgba = bgAmber },
                    new() { Title = "Changes / Meeting", Value = $"{vm.ChangesPerMeeting:0.00}", Subtitle = $"{vm.TotalMeetings} scheduled meetings", Icon = "bi-lightning", AccentColor = clrCyan, BadgeBgRgba = bgCyan }
                };
                vm.Charts = BuildManagementCharts(vm, statusColors, "Schedule Changes Trend (14 Days)");
            }

            vm.ChartsPayloadJson = JsonSerializer.Serialize(vm.Charts, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
        }

        private static List<AnalyticsChartConfig> BuildManagementCharts(AnalyticsDashboardViewModel vm, string[] statusColors, string trendTitle) =>
            new()
            {
                new() { CanvasId = "chartSlot1", Title = "Offerings Status", Type = "doughnut", Labels = ParseLabels(vm.OfferingsStatusLabelsJson), Data = ParseData(vm.OfferingsStatusDataJson), Colors = statusColors, EmptyMessage = "No offerings found for this term." },
                new() { CanvasId = "chartSlot2", Title = "Scheduled Volume by Department", Type = "bar", SeriesLabel = "Slots", Labels = ParseLabels(vm.MeetingsByDepartmentLabelsJson), Data = ParseData(vm.MeetingsByDepartmentDataJson), ColorStart = "#fbbf24", ColorEnd = "#d97706", EmptyMessage = "No published department schedules for this term yet." },
                new() { CanvasId = "chartSlot3", Title = "Top Utilized Campus Rooms", Type = "bar", SeriesLabel = "Slots", Labels = ParseLabels(vm.TopRoomsLabelsJson), Data = ParseData(vm.TopRoomsDataJson), ColorStart = "#34d399", ColorEnd = "#059669", EmptyMessage = "No published room schedules for this term yet." },
                new() { CanvasId = "chartSlot4", Title = trendTitle, Type = "line", SeriesLabel = "Changes", Labels = ParseLabels(vm.ChangesOverTimeLabelsJson), Data = ParseData(vm.ChangesOverTimeDataJson), EmptyMessage = "No schedule change activity in the last 14 days." }
            };

        private async Task<(string AcademicYear, string Semester)> GetActiveAcademicYearSemesterAsync()
        {
            var active = await _context.AcademicPeriods.AsNoTracking().FirstOrDefaultAsync(p => p.IsActive);
            if (active != null)
            {
                var academicYear = $"{active.StartDate.Year}/{active.EndDate.Year}";
                var name = (active.Name ?? "").ToLowerInvariant();
                var sem = name.Contains("ii") ? "II" : name.Contains("summer") ? "Summer" : "I";
                return (academicYear, sem);
            }

            return (DateTime.Now.Year + "/" + (DateTime.Now.Year + 1), "I");
        }

        private static string DayLabel(int dayOfWeek)
        {
            return dayOfWeek switch
            {
                1 => "Monday",
                2 => "Tuesday",
                3 => "Wednesday",
                4 => "Thursday",
                5 => "Friday",
                6 => "Saturday",
                7 => "Sunday",
                _ => dayOfWeek.ToString()
            };
        }
    }
}
