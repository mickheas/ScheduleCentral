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
        private readonly ITenantContext _tenantContext;

        public HomeController(
            ILogger<HomeController> logger,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext context,
            NotificationService notifications,
            ITenantContext tenantContext)
        {
            _logger = logger;
            _userManager = userManager;
            _context = context;
            _notifications = notifications;
            _tenantContext = tenantContext;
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

                        var instId = _tenantContext.CurrentInstitutionId ?? -1;
                        var instructors = await _userManager.GetUsersInRoleAsync("Instructor");
                        model.DepartmentInstructorsCount = instructors.Count(i =>
                            i.InstitutionId == instId &&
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

                    var instId = _tenantContext.CurrentInstitutionId ?? -1;
                    var instructors = await _userManager.GetUsersInRoleAsync("Instructor");
                    model.PendingInstructorApprovals = instructors.Count(u => u.InstitutionId == instId && !u.IsApproved);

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
                    var instId = _tenantContext.CurrentInstitutionId ?? -1;
                    model.TotalUsers = await _userManager.Users.CountAsync(u => u.InstitutionId == instId);
                    var instructors = await _userManager.GetUsersInRoleAsync("Instructor");
                    model.TotalInstructors = instructors.Count(u => u.InstitutionId == instId);
                    var students = await _userManager.GetUsersInRoleAsync("Student");
                    model.TotalStudents = students.Count(u => u.InstitutionId == instId);
                    model.PendingApprovals = await _userManager.Users.CountAsync(u => u.InstitutionId == instId && !u.IsApproved);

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

                PopulateDashboardPresentation(model);
            }
            else
            {
                PopulateLandingPresentation(model);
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

        private static void PopulateLandingPresentation(DashboardViewModel model)
        {
            model.LandingFeatures = new List<LandingFeatureItem>
            {
                new() { Slug = "automated-scheduling", Icon = "bi-calendar-check", ColorClass = "text-primary", Title = "Automated Scheduling", Description = "Generate conflict-free schedules in seconds using our advanced CSP algorithm." },
                new() { Slug = "resource-management", Icon = "bi-building-check", ColorClass = "text-success", Title = "Resource Management", Description = "Manage classrooms, labs, and studios efficiently with real-time availability tracking." },
                new() { Slug = "role-based-access", Icon = "bi-people-fill", ColorClass = "text-info", Title = "Role-Based Access", Description = "Dedicated portals for Admins, Program Officers, Departments, Instructors, Management, and Students." },
                new() { Slug = "approval-workflow", Icon = "bi-clipboard-check", ColorClass = "text-warning", Title = "Approval & Audit Pipeline", Description = "Multi-stage offering and timetable sign-off with complete change history and audit trails." },
                new() { Slug = "instructor-coordination", Icon = "bi-arrow-left-right", ColorClass = "text-primary", Title = "Instructor Swaps & Availability", Description = "Weekly availability grids, load protection, and peer-agreed schedule swap requests." },
                new() { Slug = "public-timetables", Icon = "bi-calendar2-week", ColorClass = "text-success", Title = "Public Timetables & Export", Description = "Search published section schedules by year and program with print/PDF export and alerts." }
            };

            model.DemoRoleOptions = new List<DemoRoleOption>
            {
                new() { Role = "Admin", Icon = "bi-shield-lock", ColorClass = "text-danger", Title = "System Admin", Subtitle = "Manage users & departments" },
                new() { Role = "ProgramOfficer", Icon = "bi-calendar-range", ColorClass = "text-primary", Title = "Program Officer", Subtitle = "Generate & manage schedules" },
                new() { Role = "Department", Icon = "bi-building", ColorClass = "text-success", Title = "Department Head", Subtitle = "Manage catalog & offerings" },
                new() { Role = "Instructor", Icon = "bi-person-workspace", ColorClass = "text-info", Title = "Instructor", Subtitle = "Update availability & schedule" },
                new() { Role = "TopManagement", Icon = "bi-graph-up-arrow", ColorClass = "text-warning", Title = "Top Management", Subtitle = "Review audits & approvals" },
                new() { Role = "Student", Icon = "bi-mortarboard", ColorClass = "text-secondary", Title = "Student", Subtitle = "Browse courses & schedules" }
            };
        }

        private static DashboardKpiCard GradientCard(string fromTo, string shadowColor, string textTint, string title, string value, string subtitle, string icon, string? suffix = null) =>
            new()
            {
                Title = title,
                Value = value,
                ValueSuffix = suffix,
                Subtitle = subtitle,
                MaterialIcon = icon,
                CardClasses = $"relative overflow-hidden rounded-2xl bg-gradient-to-r {fromTo} p-4 shadow-md {shadowColor}",
                TitleClasses = $"text-xs font-medium uppercase tracking-wide {textTint}",
                ValueClasses = "mt-1 text-2xl font-semibold text-white",
                SubtitleClasses = $"mt-1 text-xs {textTint}",
                IconClasses = "material-icons text-white/80 text-3xl"
            };

        private static DashboardKpiCard WhiteCard(string iconColor, string title, string value, string subtitle, string icon) =>
            new()
            {
                Title = title,
                Value = value,
                Subtitle = subtitle,
                MaterialIcon = icon,
                CardClasses = "relative overflow-hidden rounded-2xl bg-white p-4 shadow-sm ring-1 ring-slate-200",
                TitleClasses = "text-xs font-medium uppercase tracking-wide text-slate-500",
                ValueClasses = "mt-1 text-2xl font-semibold text-slate-900",
                SubtitleClasses = "mt-1 text-xs text-slate-500",
                IconClasses = $"material-icons {iconColor} text-3xl"
            };

        private void PopulateDashboardPresentation(DashboardViewModel model)
        {
            var role = string.IsNullOrWhiteSpace(model.PrimaryRole)
                ? (model.UserRoles.FirstOrDefault() ?? "User")
                : model.PrimaryRole;

            model.RoleDashboardLabel = role switch
            {
                "Department" => "Department Dashboard",
                "TopManagement" => "Executive Overview",
                "ProgramOfficer" => "Program Officer Workspace",
                "Instructor" => "Instructor Dashboard",
                "Student" => "Student Dashboard",
                "Admin" => "Admin Control Center",
                _ => "Dashboard"
            };

            model.ShowOfferingChart = string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(role, "TopManagement", StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(role, "ProgramOfficer", StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(role, "Department", StringComparison.OrdinalIgnoreCase);

            model.OfferingsChartTitle = string.Equals(role, "Department", StringComparison.OrdinalIgnoreCase)
                ? "Department Offering Status"
                : "Offering Distribution";

            if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) && model.PendingApprovals > 0)
            {
                model.HeaderAlert = new DashboardHeaderAlert
                {
                    Controller = "Admin",
                    Action = "ListUsers",
                    BadgeClasses = "inline-flex items-center rounded-lg bg-amber-500 px-3 py-1.5 text-xs font-medium text-white shadow-sm hover:bg-amber-600 text-decoration-none",
                    Icon = "bi-exclamation-triangle-fill",
                    Text = $"{model.PendingApprovals} Pending Users"
                };
            }
            else if (string.Equals(role, "TopManagement", StringComparison.OrdinalIgnoreCase) && model.PendingScheduleApprovals > 0)
            {
                model.HeaderAlert = new DashboardHeaderAlert
                {
                    Controller = "ScheduleApproval",
                    Action = "Index",
                    BadgeClasses = "inline-flex items-center rounded-lg bg-amber-500 px-3 py-1.5 text-xs font-medium text-white shadow-sm hover:bg-amber-600 text-decoration-none",
                    Icon = "bi-clipboard-check",
                    Text = $"{model.PendingScheduleApprovals} Schedules Awaiting Sign-Off"
                };
            }
            else if (string.Equals(role, "ProgramOfficer", StringComparison.OrdinalIgnoreCase) && model.SubmittedOfferingsCount > 0)
            {
                model.HeaderAlert = new DashboardHeaderAlert
                {
                    Controller = "ProgramOfficer",
                    Action = "Index1",
                    BadgeClasses = "inline-flex items-center rounded-lg bg-indigo-600 px-3 py-1.5 text-xs font-medium text-white shadow-sm hover:bg-indigo-700 text-decoration-none",
                    Icon = "bi-eye",
                    Text = $"{model.SubmittedOfferingsCount} Offerings to Review"
                };
            }

            if (HttpContext?.Items["IsDemo"] as bool? ?? false)
            {
                model.DemoWalkthrough = role switch
                {
                    "Department" => new DemoWalkthroughStep { StepBadge = "Step 1 of 7", Headline = "Submit Course Offerings to the Program Officer", Detail = "Review your department courses, configure batches/sections & room needs in Course Offerings, and submit them to the PO.", PrimaryHref = "/CourseOffering", PrimaryLabel = "Open Course Offerings", NextRole = "ProgramOfficer", NextLabel = "Next: Switch to Program Officer" },
                    "ProgramOfficer" => new DemoWalkthroughStep { StepBadge = "Steps 2, 3 & 7", Headline = "Review Offerings, Run Engine, Drag & Drop Tweak, and Submit to Top Management", Detail = "Approve offerings in Review Offering, run the CSP Engine in Generate Schedule, click a section grid to drag & drop meetings before submitting, approve instructor sign-ups, and forward the draft to Top Management.", PrimaryHref = "/Schedule", PrimaryLabel = "Open Schedule Workspace", NextRole = "TopManagement", NextLabel = "Next: Switch to Top Management" },
                    "TopManagement" => new DemoWalkthroughStep { StepBadge = "Step 4 of 7", Headline = "Authorize & Publish the Submitted Schedule", Detail = "Open Schedule Approvals, inspect the submitted timetable, and click Approve to authorize & publish it across campus.", PrimaryHref = "/ScheduleApproval", PrimaryLabel = "Open Schedule Approvals", NextRole = "Instructor", NextLabel = "Next: Switch to Instructor" },
                    "Instructor" => new DemoWalkthroughStep { StepBadge = "Step 5 of 7", Headline = "Manage Availability & Request Schedule Swaps", Detail = "Update teaching availability slots, inspect your published weekly timetable in My Schedule, and request slot swaps to the Program Officer.", PrimaryHref = "/Instructor/MySchedule", PrimaryLabel = "Open My Schedule", NextRole = "Student", NextLabel = "Next: Switch to Student" },
                    "Student" => new DemoWalkthroughStep { StepBadge = "Step 6 of 7", Headline = "Browse Published Schedules & Subscribe for Updates", Detail = "Open the Public Schedule Viewer, filter by year/program/section, print or save PDF, and enter an email in Subscribe for schedule alerts.", PrimaryHref = "/Schedule/Public", PrimaryLabel = "Open Public Schedule", NextRole = "Admin", NextLabel = "Explore Admin View" },
                    _ => new DemoWalkthroughStep { StepBadge = "Demo Walkthrough", Headline = "Manage Users, Departments & Instructor Accounts", Detail = "Create or approve user accounts, configure departments, or follow the full Department -> PO -> Top Management -> Student scheduling workflow.", PrimaryHref = "/Admin/ListUsers", PrimaryLabel = "Manage Users", NextRole = "Department", NextLabel = "Start Step 1 (Department)" }
                };
            }

            if (string.Equals(role, "Student", StringComparison.OrdinalIgnoreCase))
            {
                model.KpiCards = new List<DashboardKpiCard>
                {
                    GradientCard("from-indigo-500 to-indigo-600", "shadow-indigo-200/60", "text-indigo-100/80", "Active Term", model.ActiveAcademicYear, $"Semester {model.ActiveSemester}", "school"),
                    GradientCard("from-emerald-500 to-emerald-600", "shadow-emerald-200/60", "text-emerald-100/80", "Published Schedules", model.PublishedSchedulesCount.ToString(), $"{model.TotalMeetings} scheduled classes this term.", "event_available"),
                    WhiteCard("text-indigo-500", "Available Sections", model.TotalSections.ToString(), $"{model.PublishedSectionsCount} with published timetables.", "groups"),
                    WhiteCard("text-cyan-500", "Cataloged Courses", model.TotalCourses.ToString(), $"Across {model.TotalDepartments} departments.", "menu_book")
                };
                model.SummaryPanel = new DashboardSummaryPanel
                {
                    Title = "Timetable Access",
                    MaterialIcon = "calendar_month",
                    MaterialIconColorClass = "text-indigo-500",
                    BadgeText = "Read-Only",
                    BadgeClasses = "bg-indigo-50 text-indigo-700",
                    Items = new List<DashboardSummaryItem>
                    {
                        new() { Icon = "bi-check-circle-fill text-emerald-500", Text = $"{model.PublishedSchedulesCount} approved schedule publication(s)." },
                        new() { Icon = "bi-diagram-3-fill text-indigo-500", Text = $"{model.PublishedSectionsCount} section timetables published for {model.ActiveAcademicYear}." },
                        new() { Icon = "bi-printer text-sky-500", Text = "Filter by program & export directly to PDF." }
                    },
                    CtaLabel = "Open Public Schedule Viewer",
                    CtaController = "Schedule",
                    CtaAction = "Public"
                };
            }
            else if (string.Equals(role, "Instructor", StringComparison.OrdinalIgnoreCase))
            {
                var loadPct = model.MyAvailableHours > 0
                    ? Math.Min(100, (int)Math.Round((double)model.MyCurrentLoad / model.MyAvailableHours * 100))
                    : 0;
                model.KpiCards = new List<DashboardKpiCard>
                {
                    GradientCard("from-indigo-500 to-indigo-600", "shadow-indigo-200/60", "text-indigo-100/80", "Availability Slots", model.MyAvailabilitySlotsSelected.ToString(), "Selected teaching blocks.", "event_available"),
                    GradientCard("from-emerald-500 to-emerald-600", "shadow-emerald-200/60", "text-emerald-100/80", "Teaching Load", model.MyCurrentLoad.ToString(), "Assigned contact hours this term.", "trending_up", $" / {model.MyAvailableHours} hrs"),
                    WhiteCard("text-indigo-500", "Assigned Sections", model.MyAssignedSections.ToString(), "Course sections assigned to you.", "class"),
                    WhiteCard("text-amber-500", "Weekly Classes & Swaps", model.MyScheduledMeetings.ToString(), $"{model.MyPendingSwapRequests} pending swap requests.", "swap_horiz")
                };
                model.SummaryPanel = new DashboardSummaryPanel
                {
                    Title = "My Teaching Summary",
                    MaterialIcon = "person_pin",
                    MaterialIconColorClass = "text-emerald-500",
                    BadgeText = "Active",
                    BadgeClasses = "bg-emerald-50 text-emerald-700",
                    ProgressLabel = "Load Utilization",
                    ProgressText = $"{model.MyCurrentLoad} / {model.MyAvailableHours} hrs ({loadPct}%)",
                    ProgressPercent = loadPct,
                    Items = new List<DashboardSummaryItem>
                    {
                        new() { Icon = "bi-calendar-check text-indigo-500", Text = $"{model.MyAssignedSections} course section(s) assigned this term." },
                        new() { Icon = "bi-clock text-emerald-500", Text = $"{model.MyScheduledMeetings} published weekly class meeting(s)." },
                        new() { Icon = "bi-arrow-left-right text-amber-500", Text = $"{model.MyPendingSwapRequests} pending swap request(s)." }
                    }
                };
            }
            else if (string.Equals(role, "Department", StringComparison.OrdinalIgnoreCase))
            {
                model.KpiCards = new List<DashboardKpiCard>
                {
                    GradientCard("from-indigo-500 to-indigo-600", "shadow-indigo-200/60", "text-indigo-100/80", "Department Courses", model.DepartmentCoursesCount.ToString(), "Active catalog courses.", "menu_book"),
                    GradientCard("from-emerald-500 to-emerald-600", "shadow-emerald-200/60", "text-emerald-100/80", "Dept Offerings", model.DepartmentOfferingsCount.ToString(), $"{model.DepartmentApprovedOfferingsCount} approved.", "calendar_today"),
                    WhiteCard("text-indigo-500", "Dept Instructors", model.DepartmentInstructorsCount.ToString(), "Faculty in department.", "people"),
                    WhiteCard("text-cyan-500", "Dept Sections", model.DepartmentSectionsCount.ToString(), $"{model.TotalMeetings} scheduled meetings.", "groups")
                };
                model.SummaryPanel = new DashboardSummaryPanel
                {
                    Title = "Department Summary",
                    MaterialIcon = "apartment",
                    MaterialIconColorClass = "text-indigo-500",
                    BadgeText = model.ScopeDepartment ?? "Department",
                    BadgeClasses = "bg-indigo-50 text-indigo-700",
                    Items = new List<DashboardSummaryItem>
                    {
                        new() { Icon = "bi-journal-bookmark text-indigo-500", Text = $"{model.DepartmentCoursesCount} courses in your department catalog." },
                        new() { Icon = "bi-check-circle-fill text-emerald-500", Text = $"{model.DepartmentApprovedOfferingsCount} of {model.DepartmentOfferingsCount} offerings approved." },
                        new() { Icon = "bi-diagram-3-fill text-sky-500", Text = $"{model.DepartmentSectionsCount} sections and {model.TotalMeetings} active meetings." }
                    }
                };
            }
            else if (string.Equals(role, "ProgramOfficer", StringComparison.OrdinalIgnoreCase))
            {
                model.KpiCards = new List<DashboardKpiCard>
                {
                    GradientCard("from-indigo-500 to-indigo-600", "shadow-indigo-200/60", "text-indigo-100/80", "Offerings Queue", model.SubmittedOfferingsCount.ToString(), $"Submitted of {model.TotalOfferings} total.", "view_list"),
                    GradientCard("from-emerald-500 to-emerald-600", "shadow-emerald-200/60", "text-emerald-100/80", "Approved Offerings", model.ApprovedOfferings.ToString(), "Ready for CSP solver.", "check_circle"),
                    WhiteCard("text-indigo-500", "Pending Instructors", model.PendingInstructorApprovals.ToString(), "Registrations awaiting review.", "person_check"),
                    WhiteCard("text-amber-500", "Pending Swaps", model.PendingSwapRequests.ToString(), $"{model.TotalScheduleGrids} schedule grids tracked.", "swap_horiz")
                };
                model.SummaryPanel = BuildOperationalSummaryPanel("Scheduling Pipeline", model);
            }
            else if (string.Equals(role, "TopManagement", StringComparison.OrdinalIgnoreCase))
            {
                model.KpiCards = new List<DashboardKpiCard>
                {
                    GradientCard("from-indigo-500 to-indigo-600", "shadow-indigo-200/60", "text-indigo-100/80", "Pending Approvals", model.PendingScheduleApprovals.ToString(), "Submitted schedules awaiting sign-off.", "fact_check"),
                    GradientCard("from-emerald-500 to-emerald-600", "shadow-emerald-200/60", "text-emerald-100/80", "Approved Schedules", model.ApprovedPublicationsCount.ToString(), $"{model.TotalMeetings} published meetings.", "verified"),
                    GradientCard("from-cyan-500 to-cyan-600", "shadow-cyan-200/60", "text-cyan-100/80", "Institutional Scale", $"{model.TotalDepartments} Depts", $"{model.TotalSections} sections · {model.TotalCourses} courses.", "account_balance"),
                    GradientCard("from-amber-500 to-amber-600", "shadow-amber-200/60", "text-amber-100/80", "Audit Logs", model.TotalScheduleChanges.ToString(), "Tracked schedule modifications.", "policy")
                };
                model.SummaryPanel = new DashboardSummaryPanel
                {
                    Title = "Governance Status",
                    MaterialIcon = "verified_user",
                    MaterialIconColorClass = "text-amber-500",
                    BadgeText = "Operational",
                    BadgeClasses = "bg-emerald-50 text-emerald-700",
                    Items = new List<DashboardSummaryItem>
                    {
                        new() { Icon = "bi-clipboard-check text-amber-500", Text = $"{model.PendingScheduleApprovals} schedule publication(s) pending review." },
                        new() { Icon = "bi-check-circle-fill text-emerald-500", Text = $"{model.ApprovedPublicationsCount} approved publication(s) active." },
                        new() { Icon = "bi-shield-check text-indigo-500", Text = $"{model.TotalScheduleChanges} schedule change log entries recorded." }
                    }
                };
            }
            else
            {
                model.KpiCards = new List<DashboardKpiCard>
                {
                    GradientCard("from-indigo-500 to-indigo-600", "shadow-indigo-200/60", "text-indigo-100/80", "Users", model.TotalUsers.ToString(), $"{model.TotalInstructors} instructors, {model.TotalStudents} students.", "people"),
                    GradientCard("from-emerald-500 to-emerald-600", "shadow-emerald-200/60", "text-emerald-100/80", "Offerings", model.TotalOfferings.ToString(), $"{model.ApprovedOfferings} approved total.", "calendar_today"),
                    GradientCard("from-cyan-500 to-cyan-600", "shadow-cyan-200/60", "text-cyan-100/80", "Departments", model.TotalDepartments.ToString(), $"{model.TotalCourses} courses cataloged.", "school"),
                    GradientCard("from-amber-500 to-amber-600", "shadow-amber-200/60", "text-amber-100/80", "Pending", model.PendingApprovals.ToString(), "Accounts awaiting activation.", "person_add_alt")
                };
                model.SummaryPanel = BuildOperationalSummaryPanel("System Status", model);
            }

            model.QuickActions = BuildQuickActionsForRole(role);
        }

        private static DashboardSummaryPanel BuildOperationalSummaryPanel(string title, DashboardViewModel model) =>
            new()
            {
                Title = title,
                MaterialIcon = "health_and_safety",
                MaterialIconColorClass = "text-emerald-500",
                BadgeText = "Operational",
                BadgeClasses = "bg-emerald-50 text-emerald-700",
                Items = new List<DashboardSummaryItem>
                {
                    new() { Icon = "bi-check-circle-fill text-emerald-500", Text = $"{model.TotalScheduleGrids} schedule grids created." },
                    new() { Icon = "bi-clock-history text-indigo-500", Text = $"{model.TotalMeetings} scheduled meeting slots." },
                    new() { Icon = "bi-diagram-3-fill text-sky-500", Text = $"{model.TotalSections} sections currently tracked." }
                }
            };

        private static List<DashboardQuickAction> BuildQuickActionsForRole(string primaryRole)
        {
            var all = new[]
            {
                (Key: "admin-users", Roles: new[] { "Admin" }, Action: new DashboardQuickAction { Key = "admin-users", Icon = "bi-person-plus-fill", Title = "Manage Users", Description = "Create, approve, or manage accounts", Controller = "Admin", Action = "ListUsers" }),
                (Key: "admin-depts", Roles: new[] { "Admin" }, Action: new DashboardQuickAction { Key = "admin-depts", Icon = "bi-building", Title = "Manage Departments", Description = "Configure departments and heads", Controller = "Admin", Action = "ManageDepartments" }),

                (Key: "po-review", Roles: new[] { "ProgramOfficer" }, Action: new DashboardQuickAction { Key = "po-review", Icon = "bi-eye", Title = "Review Offerings", Description = "Inspect submitted department offerings", Controller = "ProgramOfficer", Action = "Index1" }),
                (Key: "po-schedule", Roles: new[] { "ProgramOfficer" }, Action: new DashboardQuickAction { Key = "po-schedule", Icon = "bi-cpu", Title = "Generate Schedule", Description = "Run solver and manage draft grids", Controller = "Schedule", Action = "Index" }),
                (Key: "po-planning", Roles: new[] { "ProgramOfficer" }, Action: new DashboardQuickAction { Key = "po-planning", Icon = "bi-grid-3x3-gap", Title = "Academic Planning", Description = "Academic periods, rooms, and sections", Controller = "ProgramOfficer", Action = "Index" }),
                (Key: "po-instructors", Roles: new[] { "ProgramOfficer" }, Action: new DashboardQuickAction { Key = "po-instructors", Icon = "bi-person-check", Title = "Instructor Approvals", Description = "Review pending instructor registrations", Controller = "ProgramOfficer", Action = "InstructorApprovals" }),
                (Key: "po-swaps", Roles: new[] { "ProgramOfficer" }, Action: new DashboardQuickAction { Key = "po-swaps", Icon = "bi-arrow-left-right", Title = "Swap Requests", Description = "Review instructor schedule swaps", Controller = "SwapRequest", Action = "Index" }),
                (Key: "po-history", Roles: new[] { "ProgramOfficer" }, Action: new DashboardQuickAction { Key = "po-history", Icon = "bi-diagram-3", Title = "Approved Offerings", Description = "Browse approved offerings and sections", Controller = "ProgramOfficer", Action = "History" }),

                (Key: "dept-offerings", Roles: new[] { "Department" }, Action: new DashboardQuickAction { Key = "dept-offerings", Icon = "bi-calendar-week", Title = "Course Offerings", Description = "Plan and submit semester offerings", Controller = "CourseOffering", Action = "Index" }),
                (Key: "dept-catalog", Roles: new[] { "Department" }, Action: new DashboardQuickAction { Key = "dept-catalog", Icon = "bi-journal-bookmark", Title = "Course Catalog", Description = "Maintain department courses and hours", Controller = "CourseCatalog", Action = "Index" }),

                (Key: "inst-schedule", Roles: new[] { "Instructor" }, Action: new DashboardQuickAction { Key = "inst-schedule", Icon = "bi-calendar3", Title = "My Weekly Schedule", Description = "View assigned classes and rooms", Controller = "Instructor", Action = "MySchedule" }),
                (Key: "inst-availability", Roles: new[] { "Instructor" }, Action: new DashboardQuickAction { Key = "inst-availability", Icon = "bi-calendar-week-fill", Title = "My Availability", Description = "Update preferred teaching time slots", Controller = "Instructor", Action = "Availability" }),
                (Key: "inst-swaps", Roles: new[] { "Instructor" }, Action: new DashboardQuickAction { Key = "inst-swaps", Icon = "bi-arrow-left-right", Title = "Swap Requests", Description = "Request or respond to slot swaps", Controller = "SwapRequest", Action = "Index" }),

                (Key: "exec-approvals", Roles: new[] { "TopManagement", "Admin" }, Action: new DashboardQuickAction { Key = "exec-approvals", Icon = "bi-clipboard-check", Title = "Schedule Approvals", Description = "Review and sign off submitted timetables", Controller = "ScheduleApproval", Action = "Index" }),
                (Key: "exec-audit", Roles: new[] { "TopManagement", "Admin" }, Action: new DashboardQuickAction { Key = "exec-audit", Icon = "bi-shield-check", Title = "Schedule Audit", Description = "Inspect post-generation timetable changes", Controller = "Schedule", Action = "Audit" }),
                (Key: "exec-history", Roles: new[] { "TopManagement" }, Action: new DashboardQuickAction { Key = "exec-history", Icon = "bi-clock-history", Title = "Schedule History", Description = "View published schedule meetings archive", Controller = "Schedule", Action = "MeetingsHistory" }),

                (Key: "student-public", Roles: new[] { "Student", "Department", "TopManagement", "Instructor" }, Action: new DashboardQuickAction { Key = "student-public", Icon = "bi-calendar-event", Title = "Browse Public Schedule", Description = "Search timetables by year and section", Controller = "Schedule", Action = "Public" }),
                (Key: "role-analytics", Roles: new[] { "Admin", "TopManagement", "ProgramOfficer", "Department", "Instructor", "Student" }, Action: new DashboardQuickAction { Key = "role-analytics", Icon = "bi-graph-up", Title = "Analytics", Description = "Open role-tailored schedule insights", Controller = "Analytics", Action = "Index" }),
                (Key: "profile", Roles: Array.Empty<string>(), Action: new DashboardQuickAction { Key = "profile", Icon = "bi-gear-fill", Title = "Profile Settings", Description = "Update password and account details", Controller = "", Action = "" })
            };

            return all
                .Where(a => a.Roles.Length == 0 || a.Roles.Any(r => string.Equals(r, primaryRole, StringComparison.OrdinalIgnoreCase)))
                .GroupBy(a => a.Key, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First().Action)
                .ToList();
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
                    AccentGradient = "linear-gradient(180deg, #cbdbe9 0%, #3b6f9c 100%)",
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
                    AccentGradient = "linear-gradient(135deg, #b8cde0 0%, #3b6f9c 100%)",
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
                    AccentGradient = "linear-gradient(135deg, #6b96bc 0%, #3b6f9c 100%)",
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
                    AccentGradient = "linear-gradient(135deg, #8fb1cf 0%, #2f5b82 100%)",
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
                    AccentGradient = "linear-gradient(135deg, #9dbad4 0%, #3b6f9c 100%)",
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
                    AccentGradient = "linear-gradient(135deg, #cbdbe9 0%, #6b96bc 100%)",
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
