using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScheduleCentral.Data;
using ScheduleCentral.Models;
using ScheduleCentral.Models.ViewModels;
using ScheduleCentral.Services;
using System.Security.Claims;

namespace ScheduleCentral.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;
        private readonly NotificationService _notifications;

        public HomeController(
            ILogger<HomeController> logger,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext context,
            NotificationService notifications)
        {
            _logger = logger;
            _userManager = userManager;
            _context = context;
            _notifications = notifications;
        }

        public async Task<IActionResult> Index()
        {
            var model = new DashboardViewModel
            {
                IsAuthenticated = User.Identity?.IsAuthenticated ?? false
            };

            if (model.IsAuthenticated)
            {
                var user = await _userManager.GetUserAsync(User);
                IList<string> roles = new List<string>();
                if (user != null)
                {
                    model.UserName = !string.IsNullOrWhiteSpace(user.FirstName)
                        ? user.FirstName
                        : (user.UserName ?? "User");
                    roles = await _userManager.GetRolesAsync(user);
                    model.UserRoles = roles;

                    model.UnreadNotifications = await _notifications.GetUnreadCountAsync(user.Id);
                    model.RecentNotifications = await _notifications.GetRecentAsync(user.Id, take: 6);
                }
                else
                {
                    model.UserName = User.Identity?.Name ?? "User";
                    roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct().ToList();
                    model.UserRoles = roles;
                }

                string PickRole(params string[] ordered)
                {
                    foreach (var r in ordered)
                    {
                        if (roles.Any(x => string.Equals(x, r, StringComparison.OrdinalIgnoreCase)))
                            return r;
                    }
                    return roles.FirstOrDefault() ?? "User";
                }

                model.PrimaryRole = PickRole("Admin", "TopManagement", "ProgramOfficer", "Department", "Instructor", "Student");

                var (activeYear, activeSemester) = await GetActiveAcademicYearSemesterAsync();
                model.ActiveAcademicYear = activeYear;
                model.ActiveSemester = activeSemester;

                var approvedPubIds = await _context.SchedulePublications
                    .AsNoTracking()
                    .Where(p => p.AcademicYear == activeYear
                                && p.Semester == activeSemester
                                && p.Status == SchedulePublicationStatus.Approved)
                    .Select(p => p.Id)
                    .ToListAsync();

                if (string.Equals(model.PrimaryRole, "Instructor", StringComparison.OrdinalIgnoreCase) && user != null)
                {
                    model.MyAvailableHours = user.AvailableHours;
                    if (!string.IsNullOrWhiteSpace(user.AvailabilitySlots))
                    {
                        model.MyAvailabilitySlotsSelected = user.AvailabilitySlots
                            .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => s.Trim())
                            .Count(s => !string.IsNullOrWhiteSpace(s));
                    }

                    var myOfferingSections = await _context.CourseOfferingSections
                        .AsNoTracking()
                        .Include(s => s.Course)
                        .Include(s => s.CourseOffering)
                        .Include(s => s.SectionInstructors)
                        .Where(s => s.CourseOffering != null
                                    && s.CourseOffering.AcademicYear == activeYear
                                    && s.CourseOffering.Semester == activeSemester
                                    && (s.InstructorId == user.Id
                                        || s.SectionInstructors.Any(si => si.InstructorId == user.Id)))
                        .ToListAsync();

                    model.MyAssignedSections = myOfferingSections.Count;
                    model.MyCurrentLoad = myOfferingSections.Sum(s =>
                        s.AssignedContactHours > 0
                            ? s.AssignedContactHours
                            : (s.Course?.ContactHours ?? 0));

                    if (approvedPubIds.Count > 0)
                    {
                        model.MyScheduledMeetings = await _context.ScheduleMeetings
                            .AsNoTracking()
                            .CountAsync(m => m.SchedulePublicationId.HasValue
                                             && approvedPubIds.Contains(m.SchedulePublicationId.Value)
                                             && m.InstructorId == user.Id);
                    }

                    var pendingSwapStatuses = new[]
                    {
                        ScheduleSwapRequestStatus.PendingProgramOfficerReview,
                        ScheduleSwapRequestStatus.PendingPeerReview,
                        ScheduleSwapRequestStatus.PendingFinalProgramOfficerApproval
                    };

                    model.MyPendingSwapRequests = await _context.ScheduleSwapRequests
                        .AsNoTracking()
                        .CountAsync(r => (r.RequesterInstructorId == user.Id || r.PeerInstructorId == user.Id)
                                         && pendingSwapStatuses.Contains(r.Status));
                }
                else if (string.Equals(model.PrimaryRole, "Student", StringComparison.OrdinalIgnoreCase))
                {
                    model.TotalDepartments = await _context.Departments.AsNoTracking().CountAsync();
                    model.TotalCourses = await _context.Courses.AsNoTracking().CountAsync();
                    model.TotalSections = await _context.Sections.AsNoTracking().CountAsync();
                    model.TotalScheduleGrids = await _context.ScheduleGrids.AsNoTracking().CountAsync();
                    model.PublishedSchedulesCount = await _context.SchedulePublications
                        .AsNoTracking()
                        .CountAsync(p => p.Status == SchedulePublicationStatus.Approved);

                    if (approvedPubIds.Count > 0)
                    {
                        model.PublishedSectionsCount = await _context.ScheduleMeetings
                            .AsNoTracking()
                            .Where(m => m.SchedulePublicationId.HasValue
                                        && approvedPubIds.Contains(m.SchedulePublicationId.Value))
                            .Select(m => m.ScheduleGrid.SectionId)
                            .Distinct()
                            .CountAsync();

                        model.TotalMeetings = await _context.ScheduleMeetings
                            .AsNoTracking()
                            .CountAsync(m => m.SchedulePublicationId.HasValue
                                             && approvedPubIds.Contains(m.SchedulePublicationId.Value));
                    }
                }
                else if (string.Equals(model.PrimaryRole, "Department", StringComparison.OrdinalIgnoreCase) && user != null)
                {
                    var deptName = !string.IsNullOrWhiteSpace(user.Department)
                        ? user.Department.Trim()
                        : (await _context.Departments.AsNoTracking()
                            .Where(d => d.HeadId == user.Id)
                            .Select(d => d.Name)
                            .FirstOrDefaultAsync() ?? "");

                    model.ScopeDepartment = deptName;

                    if (!string.IsNullOrWhiteSpace(deptName))
                    {
                        model.DepartmentCoursesCount = await _context.Courses
                            .AsNoTracking()
                            .CountAsync(c => c.Department == deptName);

                        var deptOfferings = await _context.CourseOfferings
                            .AsNoTracking()
                            .Where(o => o.Department == deptName)
                            .ToListAsync();

                        model.DepartmentOfferingsCount = deptOfferings.Count;
                        model.DepartmentApprovedOfferingsCount = deptOfferings.Count(o => o.Status == OfferingStatus.Approved);
                        model.OfferingsByStatus = deptOfferings
                            .GroupBy(o => o.Status)
                            .ToDictionary(g => g.Key.ToString(), g => g.Count());

                        var instructors = await _userManager.GetUsersInRoleAsync("Instructor");
                        model.DepartmentInstructorsCount = instructors.Count(i =>
                            string.Equals(i.Department?.Trim(), deptName, StringComparison.OrdinalIgnoreCase));

                        model.DepartmentSectionsCount = await _context.Sections
                            .AsNoTracking()
                            .Include(s => s.Batch)
                                .ThenInclude(b => b.Department)
                            .CountAsync(s => s.Batch.Department.Name == deptName);

                        model.TotalMeetings = approvedPubIds.Count == 0
                            ? 0
                            : await _context.ScheduleMeetings
                                .AsNoTracking()
                                .Include(m => m.ScheduleGrid)
                                    .ThenInclude(g => g.Section)
                                        .ThenInclude(s => s.Batch)
                                            .ThenInclude(b => b.Department)
                                .CountAsync(m => m.SchedulePublicationId.HasValue
                                                 && approvedPubIds.Contains(m.SchedulePublicationId.Value)
                                                 && m.ScheduleGrid.Section.Batch.Department.Name == deptName);
                    }
                }
                else if (string.Equals(model.PrimaryRole, "ProgramOfficer", StringComparison.OrdinalIgnoreCase))
                {
                    model.TotalOfferings = await _context.CourseOfferings.AsNoTracking().CountAsync();
                    model.ApprovedOfferings = await _context.CourseOfferings.AsNoTracking().CountAsync(o => o.Status == OfferingStatus.Approved);
                    model.SubmittedOfferingsCount = await _context.CourseOfferings.AsNoTracking().CountAsync(o => o.Status == OfferingStatus.Submitted);
                    model.TotalSections = await _context.Sections.AsNoTracking().CountAsync();
                    model.TotalScheduleGrids = await _context.ScheduleGrids.AsNoTracking().CountAsync();
                    model.TotalMeetings = await _context.ScheduleMeetings.AsNoTracking().CountAsync();

                    var instructors = await _userManager.GetUsersInRoleAsync("Instructor");
                    model.PendingInstructorApprovals = instructors.Count(u => !u.IsApproved);

                    var poSwapStatuses = new[]
                    {
                        ScheduleSwapRequestStatus.PendingProgramOfficerReview,
                        ScheduleSwapRequestStatus.PendingFinalProgramOfficerApproval
                    };
                    model.PendingSwapRequests = await _context.ScheduleSwapRequests
                        .AsNoTracking()
                        .CountAsync(r => poSwapStatuses.Contains(r.Status));

                    var statusCounts = await _context.CourseOfferings
                        .AsNoTracking()
                        .GroupBy(o => o.Status)
                        .Select(g => new { Status = g.Key, Count = g.Count() })
                        .ToListAsync();
                    model.OfferingsByStatus = statusCounts.ToDictionary(x => x.Status.ToString(), x => x.Count);
                }
                else if (string.Equals(model.PrimaryRole, "TopManagement", StringComparison.OrdinalIgnoreCase))
                {
                    model.PendingScheduleApprovals = await _context.SchedulePublications
                        .AsNoTracking()
                        .CountAsync(p => p.Status == SchedulePublicationStatus.Submitted);
                    model.ApprovedPublicationsCount = await _context.SchedulePublications
                        .AsNoTracking()
                        .CountAsync(p => p.Status == SchedulePublicationStatus.Approved);
                    model.TotalScheduleChanges = await _context.ScheduleChangeLogs.AsNoTracking().CountAsync();

                    model.TotalDepartments = await _context.Departments.AsNoTracking().CountAsync();
                    model.TotalCourses = await _context.Courses.AsNoTracking().CountAsync();
                    model.TotalOfferings = await _context.CourseOfferings.AsNoTracking().CountAsync();
                    model.ApprovedOfferings = await _context.CourseOfferings.AsNoTracking().CountAsync(o => o.Status == OfferingStatus.Approved);
                    model.TotalSections = await _context.Sections.AsNoTracking().CountAsync();
                    model.TotalScheduleGrids = await _context.ScheduleGrids.AsNoTracking().CountAsync();
                    model.TotalMeetings = await _context.ScheduleMeetings.AsNoTracking().CountAsync();

                    var statusCounts = await _context.CourseOfferings
                        .AsNoTracking()
                        .GroupBy(o => o.Status)
                        .Select(g => new { Status = g.Key, Count = g.Count() })
                        .ToListAsync();
                    model.OfferingsByStatus = statusCounts.ToDictionary(x => x.Status.ToString(), x => x.Count);
                }
                else
                {
                    // Admin (and fallback)
                    model.TotalUsers = await _userManager.Users.CountAsync();
                    var instructors = await _userManager.GetUsersInRoleAsync("Instructor");
                    model.TotalInstructors = instructors.Count;
                    var students = await _userManager.GetUsersInRoleAsync("Student");
                    model.TotalStudents = students.Count;
                    model.PendingApprovals = await _userManager.Users.CountAsync(u => !u.IsApproved);

                    model.TotalDepartments = await _context.Departments.AsNoTracking().CountAsync();
                    model.TotalCourses = await _context.Courses.AsNoTracking().CountAsync();
                    model.TotalOfferings = await _context.CourseOfferings.AsNoTracking().CountAsync();
                    model.ApprovedOfferings = await _context.CourseOfferings.AsNoTracking().CountAsync(o => o.Status == OfferingStatus.Approved);
                    model.TotalSections = await _context.Sections.AsNoTracking().CountAsync();
                    model.TotalScheduleGrids = await _context.ScheduleGrids.AsNoTracking().CountAsync();
                    model.TotalMeetings = await _context.ScheduleMeetings.AsNoTracking().CountAsync();

                    var statusCounts = await _context.CourseOfferings
                        .AsNoTracking()
                        .GroupBy(o => o.Status)
                        .Select(g => new { Status = g.Key, Count = g.Count() })
                        .ToListAsync();
                    model.OfferingsByStatus = statusCounts.ToDictionary(x => x.Status.ToString(), x => x.Count);
                }
            }

            return View(model);
        }

        [HttpGet("Features/{slug?}")]
        [HttpGet("Home/Feature/{slug?}")]
        public IActionResult Feature(string? slug)
        {
            var key = string.IsNullOrWhiteSpace(slug)
                ? "automated-scheduling"
                : slug.Trim().ToLowerInvariant();

            var features = BuildFeatureCatalog();
            if (!features.TryGetValue(key, out var detail))
            {
                return NotFound();
            }

            detail.OtherFeatures = features.Values
                .Where(f => !string.Equals(f.Slug, detail.Slug, StringComparison.OrdinalIgnoreCase))
                .Select(f => new FeatureLinkSummary
                {
                    Slug = f.Slug,
                    Title = f.Title,
                    ShortSummary = f.Subtitle,
                    Icon = f.Icon
                })
                .ToList();

            return View(detail);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [Route("Home/Error/{statusCode?}")]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error(int? statusCode = null)
        {
            var exceptionFeature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
            var resolvedCode = statusCode
                ?? (exceptionFeature != null ? 500 : (Response.StatusCode >= 400 ? Response.StatusCode : 500));

            if (resolvedCode < 400 || resolvedCode > 599)
            {
                resolvedCode = 500;
            }

            Response.StatusCode = resolvedCode;

            var (title, message) = resolvedCode switch
            {
                400 => ("Bad Request", "The request could not be understood or contained invalid parameters."),
                401 => ("Unauthorized", "Authentication is required to access this resource."),
                403 => ("Forbidden", "You do not have permission to access this resource."),
                404 => ("Not Found", "The page or resource you requested could not be found."),
                405 => ("Method Not Allowed", "This request method is not supported for the requested page."),
                408 => ("Request Timeout", "The server timed out waiting for the request."),
                429 => ("Too Many Requests", "You have made too many requests in a short time. Please wait a moment and try again."),
                500 => ("Internal Server Error", "An unexpected error occurred while processing your request."),
                502 => ("Bad Gateway", "Received an invalid response from an upstream server."),
                503 => ("Service Unavailable", "The service is temporarily unavailable. Please try again shortly."),
                _ => ($"HTTP {resolvedCode}", "An unexpected error occurred while processing your request.")
            };

            return View(new ErrorViewModel
            {
                StatusCode = resolvedCode,
                ErrorTitle = title,
                ErrorMessage = message
            });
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

        private static Dictionary<string, FeatureDetailViewModel> BuildFeatureCatalog()
        {
            return new Dictionary<string, FeatureDetailViewModel>(StringComparer.OrdinalIgnoreCase)
            {
                ["automated-scheduling"] = new FeatureDetailViewModel
                {
                    Slug = "automated-scheduling",
                    BadgeText = "CSP Solver Engine",
                    Title = "Automated Scheduling",
                    Subtitle = "Generate conflict-free academic timetables using a Constraint Satisfaction Problem (CSP) solver.",
                    Overview = "ScheduleCentral models timetabling as a formal Constraint Satisfaction Problem. Once department offerings are approved and sections are generated, the solver automatically places every lecture and lab session into valid rooms and time slots while guaranteeing zero double-bookings across instructors, rooms, and student sections.",
                    Icon = "bi-calendar-check",
                    AccentGradient = "linear-gradient(135deg, #4f46e5 0%, #0284c7 100%)",
                    PrimaryCtaLabel = "Browse Public Schedule",
                    PrimaryCtaUrl = "/Schedule/Public",
                    DemoRole = "ProgramOfficer",
                    DemoRoleLabel = "Program Officer",
                    Highlights = new List<FeatureHighlightItem>
                    {
                        new() { Title = "Zero Double-Bookings", Description = "Enforces strict mutual exclusion per section, instructor, and room across every day and slot.", Icon = "bi-shield-check" },
                        new() { Title = "Course-Hour Precision", Description = "Splits lecture and lab hours accurately according to each course definition.", Icon = "bi-clock-history" },
                        new() { Title = "REG & EXT Formats", Description = "Supports Regular (Mon–Fri, 8 periods) as well as Night and Weekend Extension schedules.", Icon = "bi-grid-3x3-gap" },
                        new() { Title = "Instructor Preferences", Description = "Respects instructor weekly availability windows and maximum teaching load limits.", Icon = "bi-person-check" }
                    },
                    WorkflowSteps = new List<string>
                    {
                        "Departments build and submit their semester course offerings with section counts and instructors.",
                        "The Program Officer reviews offerings, approves them, and generates academic batches and sections.",
                        "The CSP solver assigns meetings to conflict-free slots and compatible rooms.",
                        "Program Officers can inspect or fine-tune the draft grid before submitting it for executive approval."
                    }
                },
                ["resource-management"] = new FeatureDetailViewModel
                {
                    Slug = "resource-management",
                    BadgeText = "Facilities & Capacity",
                    Title = "Resource Management",
                    Subtitle = "Allocate lecture halls, computer labs, and design studios with capacity and room-type matching.",
                    Overview = "Every section and course in CSMS has specific facility needs. Rooms are modeled independently with room types and seating capacities so specialized classes like programming labs or architecture studios are never assigned to incompatible classrooms.",
                    Icon = "bi-building-check",
                    AccentGradient = "linear-gradient(135deg, #059669 0%, #0d9488 100%)",
                    PrimaryCtaLabel = "View Active Timetables",
                    PrimaryCtaUrl = "/Schedule/Public",
                    DemoRole = "ProgramOfficer",
                    DemoRoleLabel = "Program Officer",
                    Highlights = new List<FeatureHighlightItem>
                    {
                        new() { Title = "Typed Room Catalog", Description = "Supports Lecture Halls, Computer Labs, Design Studios, Lecture Rooms, and Projector Rooms.", Icon = "bi-door-open" },
                        new() { Title = "Capacity Constraints", Description = "Matches section enrollment counts against room seating capacity during generation.", Icon = "bi-people" },
                        new() { Title = "Utilization Analytics", Description = "Tracks room occupancy percentages and highlights the most heavily booked spaces.", Icon = "bi-bar-chart" },
                        new() { Title = "Department Visibility", Description = "Allows cross-department visibility for shared management and common courses.", Icon = "bi-diagram-2" }
                    },
                    WorkflowSteps = new List<string>
                    {
                        "Program Officers maintain the campus room inventory and room types.",
                        "Department Heads specify required room types for each course section in their offering.",
                        "The scheduler filters candidate rooms by type, capacity, and free time slots.",
                        "Utilization metrics surface room bottlenecks in the Analytics dashboard."
                    }
                },
                ["role-based-access"] = new FeatureDetailViewModel
                {
                    Slug = "role-based-access",
                    BadgeText = "Governance & Portals",
                    Title = "Role-Based Access",
                    Subtitle = "Dedicated portals and tailored dashboards for Admins, Program Officers, Department Heads, Instructors, Top Management, and Students.",
                    Overview = "ScheduleCentral separates responsibilities across six specialized academic and administrative roles. Each user sees only the tools, dashboards, analytics, and approval queues relevant to their position—preventing unauthorized edits and keeping workflows clean.",
                    Icon = "bi-people-fill",
                    AccentGradient = "linear-gradient(135deg, #0ea5e9 0%, #6366f1 100%)",
                    PrimaryCtaLabel = "Login to Portal",
                    PrimaryCtaUrl = "/Identity/Account/Login",
                    DemoRole = "Admin",
                    DemoRoleLabel = "System Admin",
                    Highlights = new List<FeatureHighlightItem>
                    {
                        new() { Title = "Six Distinct Roles", Description = "Admin, Program Officer, Department Head, Instructor, Top Management, and Student.", Icon = "bi-person-badge" },
                        new() { Title = "Custom Dashboards", Description = "Every role gets metrics, quick actions, and analytics scoped to its real domain.", Icon = "bi-speedometer2" },
                        new() { Title = "Approval Gating", Description = "Self-registered instructors require administrative approval before logging in.", Icon = "bi-lock" },
                        new() { Title = "Isolated Demo Sandbox", Description = "Preview any role safely using an isolated per-session in-memory SQLite database.", Icon = "bi-play-circle" }
                    },
                    WorkflowSteps = new List<string>
                    {
                        "System Admins manage user accounts, role assignments, and academic departments.",
                        "Department Heads curate department courses and submit semester offerings.",
                        "Program Officers coordinate approvals, sections, swaps, and CSP schedule generation.",
                        "Top Management performs final schedule sign-off and reviews the audit log, while Instructors and Students view their timetables."
                    }
                },
                ["approval-workflow"] = new FeatureDetailViewModel
                {
                    Slug = "approval-workflow",
                    BadgeText = "Quality & Audit",
                    Title = "Approval & Audit Pipeline",
                    Subtitle = "Structured multi-stage sign-off from course offering creation to executive schedule publication and change auditing.",
                    Overview = "No timetable goes live by accident. Course offerings follow a tracked lifecycle (Creation, Draft, Submitted, Approved/Rejected), and generated schedule publications move from Draft to Submitted for Top Management review with complete audit logs of every post-generation change.",
                    Icon = "bi-clipboard-check",
                    AccentGradient = "linear-gradient(135deg, #d97706 0%, #ea580c 100%)",
                    PrimaryCtaLabel = "Explore as Top Management",
                    PrimaryCtaUrl = "/Demo?role=TopManagement",
                    DemoRole = "TopManagement",
                    DemoRoleLabel = "Top Management",
                    Highlights = new List<FeatureHighlightItem>
                    {
                        new() { Title = "Offering Review Feedback", Description = "Program Officers can approve offerings or return them with rejection reasons.", Icon = "bi-chat-square-text" },
                        new() { Title = "Executive Sign-Off", Description = "Top Management inspects submitted schedules before publishing them campus-wide.", Icon = "bi-award" },
                        new() { Title = "Full Change Audit Trail", Description = "Logs old/new day and slot changes, change type, author, and timestamps.", Icon = "bi-shield-lock" },
                        new() { Title = "Real-Time Notifications", Description = "Notifies stakeholders automatically at every submission, approval, or rejection.", Icon = "bi-bell" }
                    },
                    WorkflowSteps = new List<string>
                    {
                        "Department Heads finalize course offerings and submit them to the Program Officer.",
                        "Program Officers approve valid offerings, generate schedules, and submit a publication.",
                        "Top Management reviews the submitted timetable across departments and approves or rejects it.",
                        "Approved publications become visible on the Public Schedule Viewer and trigger subscriber alerts."
                    }
                },
                ["instructor-coordination"] = new FeatureDetailViewModel
                {
                    Slug = "instructor-coordination",
                    BadgeText = "Faculty Scheduling",
                    Title = "Instructor Availability & Swaps",
                    Subtitle = "Capture weekly availability slots, enforce load limits, and manage peer-agreed slot swaps.",
                    Overview = "Instructors can self-register, declare their preferred teaching slots across Regular and Extension blocks, inspect their published weekly timetable, and initiate structured schedule swap requests—either moving to an empty slot or swapping with a peer instructor subject to Program Officer approval.",
                    Icon = "bi-arrow-left-right",
                    AccentGradient = "linear-gradient(135deg, #0891b2 0%, #2563eb 100%)",
                    PrimaryCtaLabel = "Register as Instructor",
                    PrimaryCtaUrl = "/Account/RegisterInstructor",
                    DemoRole = "Instructor",
                    DemoRoleLabel = "Instructor",
                    Highlights = new List<FeatureHighlightItem>
                    {
                        new() { Title = "Weekly Availability Grid", Description = "Instructors toggle preferred teaching time blocks ahead of schedule generation.", Icon = "bi-calendar-week" },
                        new() { Title = "Load Cap Protection", Description = "Prevents assigning contact hours beyond an instructor's configured teaching limit.", Icon = "bi-speedometer" },
                        new() { Title = "Two-Step Swap Workflow", Description = "Supports Program Officer review and peer instructor agreement before applying swaps.", Icon = "bi-people" },
                        new() { Title = "Personal Timetable View", Description = "Dedicated weekly grid showing courses, rooms, sections, and pending swap status.", Icon = "bi-calendar3" }
                    },
                    WorkflowSteps = new List<string>
                    {
                        "Instructors register and get approved by a Program Officer or Administrator.",
                        "Each instructor marks available time slots on their availability grid.",
                        "After publication, instructors view their personal schedule and submit swap requests if needed.",
                        "Once approved by peer and Program Officer, the timetable updates and logs the change."
                    }
                },
                ["public-timetables"] = new FeatureDetailViewModel
                {
                    Slug = "public-timetables",
                    BadgeText = "Student & Guest Access",
                    Title = "Public Timetables & Export",
                    Subtitle = "Search published schedules by academic year, department, program type, and section—with print/PDF export.",
                    Overview = "Students and guests do not need complex menus to find their class schedule. The Public Schedule Viewer exposes approved timetables cleanly by Academic Year, Department/Program, Regular vs Extension mode, and Section, complete with print-friendly PDF layout and email update subscriptions.",
                    Icon = "bi-calendar2-week",
                    AccentGradient = "linear-gradient(135deg, #7c3aed 0%, #4f46e5 100%)",
                    PrimaryCtaLabel = "Open Public Schedule Viewer",
                    PrimaryCtaUrl = "/Schedule/Public",
                    DemoRole = "Student",
                    DemoRoleLabel = "Student",
                    Highlights = new List<FeatureHighlightItem>
                    {
                        new() { Title = "Zero-Friction Filtering", Description = "Filter immediately by Academic Year, Program, Regular/Extension, and Section.", Icon = "bi-funnel" },
                        new() { Title = "Print & Save as PDF", Description = "Built-in print stylesheet formats the timetable cleanly for offline use.", Icon = "bi-printer" },
                        new() { Title = "Email Subscriptions", Description = "Students can subscribe to receive notifications whenever their section schedule updates.", Icon = "bi-envelope-check" },
                        new() { Title = "Read-Only Safety", Description = "Published schedules remain protected from accidental edits.", Icon = "bi-eye" }
                    },
                    WorkflowSteps = new List<string>
                    {
                        "Select an Academic Year and Department/Program in the Public Schedule Viewer.",
                        "Narrow by Regular or Extension program type and choose your target section.",
                        "Inspect the weekly matrix of courses, rooms, and instructors.",
                        "Print/Save as PDF or subscribe with your email for schedule change notifications."
                    }
                }
            };
        }
    }
}
