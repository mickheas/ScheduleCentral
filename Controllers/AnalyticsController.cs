using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using ScheduleCentral.Models.ViewModels;
using System.Security.Claims;
using System.Text.Json;

namespace ScheduleCentral.Controllers
{
    [Authorize(Roles = "ProgramOfficer,Department,TopManagement,Instructor,Admin,Student")]
    public class AnalyticsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AnalyticsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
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

                    var allInstructors = await _userManager.GetUsersInRoleAsync("Instructor");
                    vm.DepartmentTotalInstructors = allInstructors.Count(i =>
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
                    vm.TotalUsers = await _userManager.Users.CountAsync();
                    vm.PendingUserApprovals = await _userManager.Users.CountAsync(u => !u.IsApproved);

                    var roleOrder = new[] { "Admin", "ProgramOfficer", "Department", "Instructor", "TopManagement", "Student" };
                    var roleLabels = new List<string>();
                    var roleCounts = new List<int>();
                    foreach (var rName in roleOrder)
                    {
                        var inRole = await _userManager.GetUsersInRoleAsync(rName);
                        roleLabels.Add(rName);
                        roleCounts.Add(inRole.Count);
                    }

                    vm.UserRolesLabelsJson = JsonSerializer.Serialize(roleLabels);
                    vm.UserRolesDataJson = JsonSerializer.Serialize(roleCounts);
                }
            }

            return View(vm);
        }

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
