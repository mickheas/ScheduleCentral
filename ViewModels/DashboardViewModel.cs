namespace ScheduleCentral.Models.ViewModels
{
    public class DashboardViewModel
    {
        // User Stats
        public int TotalUsers { get; set; }
        public int TotalInstructors { get; set; }
        public int TotalStudents { get; set; }
        public int PendingApprovals { get; set; }

        // System / Offering Stats
        public int TotalDepartments { get; set; }
        public int TotalCourses { get; set; }
        public int TotalOfferings { get; set; }
        public int ApprovedOfferings { get; set; }
        public int SubmittedOfferingsCount { get; set; }
        public int TotalSections { get; set; }
        public int TotalScheduleGrids { get; set; }
        public int TotalMeetings { get; set; }

        // Active Academic Period Context
        public string ActiveAcademicYear { get; set; } = "";
        public string ActiveSemester { get; set; } = "";

        // Offerings grouped by status (for charts)
        public IDictionary<string, int> OfferingsByStatus { get; set; } = new Dictionary<string, int>();

        // Instructor-specific stats for personalized dashboard
        public int MyAvailableHours { get; set; }
        public int MyCurrentLoad { get; set; }
        public int MyAssignedSections { get; set; }
        public int MyAvailabilitySlotsSelected { get; set; }
        public int MyScheduledMeetings { get; set; }
        public int MyPendingSwapRequests { get; set; }

        // Department Head-specific stats
        public string? ScopeDepartment { get; set; }
        public int DepartmentCoursesCount { get; set; }
        public int DepartmentOfferingsCount { get; set; }
        public int DepartmentApprovedOfferingsCount { get; set; }
        public int DepartmentInstructorsCount { get; set; }
        public int DepartmentSectionsCount { get; set; }

        // Program Officer-specific stats
        public int PendingInstructorApprovals { get; set; }
        public int PendingSwapRequests { get; set; }

        // Top Management-specific stats
        public int PendingScheduleApprovals { get; set; }
        public int ApprovedPublicationsCount { get; set; }
        public int TotalScheduleChanges { get; set; }

        // Student-specific stats
        public int PublishedSchedulesCount { get; set; }
        public int PublishedSectionsCount { get; set; }

        // Current User Context
        public string UserName { get; set; } = "";
        public IList<string> UserRoles { get; set; } = new List<string>();
        public bool IsAuthenticated { get; set; }

        // Primary role for dashboard look & feel
        public string PrimaryRole { get; set; } = "";

        public int UnreadNotifications { get; set; }
        public List<ScheduleCentral.Models.UserNotification> RecentNotifications { get; set; } = new();

        // Role-scoped UI presentation models
        public string RoleDashboardLabel { get; set; } = "Dashboard";
        public bool ShowOfferingChart { get; set; }
        public string OfferingsChartTitle { get; set; } = "Offering Distribution";
        public List<LandingFeatureItem> LandingFeatures { get; set; } = new();
        public List<DemoRoleOption> DemoRoleOptions { get; set; } = new();
        public List<DashboardKpiCard> KpiCards { get; set; } = new();
        public List<DashboardQuickAction> QuickActions { get; set; } = new();
        public DashboardHeaderAlert? HeaderAlert { get; set; }
        public DemoWalkthroughStep? DemoWalkthrough { get; set; }
        public DashboardSummaryPanel? SummaryPanel { get; set; }
    }

    public class LandingFeatureItem
    {
        public string Slug { get; set; } = "";
        public string Icon { get; set; } = "";
        public string ColorClass { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class DemoRoleOption
    {
        public string Role { get; set; } = "";
        public string Icon { get; set; } = "";
        public string ColorClass { get; set; } = "";
        public string Title { get; set; } = "";
        public string Subtitle { get; set; } = "";
    }

    public class DashboardKpiCard
    {
        public string Title { get; set; } = "";
        public string Value { get; set; } = "";
        public string? ValueSuffix { get; set; }
        public string Subtitle { get; set; } = "";
        public string MaterialIcon { get; set; } = "";
        public string CardClasses { get; set; } = "";
        public string TitleClasses { get; set; } = "";
        public string ValueClasses { get; set; } = "";
        public string SubtitleClasses { get; set; } = "";
        public string IconClasses { get; set; } = "";
    }

    public class DashboardQuickAction
    {
        public string Key { get; set; } = "";
        public string Icon { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string Controller { get; set; } = "";
        public string Action { get; set; } = "";
    }

    public class DashboardHeaderAlert
    {
        public string Controller { get; set; } = "";
        public string Action { get; set; } = "";
        public string BadgeClasses { get; set; } = "";
        public string Icon { get; set; } = "";
        public string Text { get; set; } = "";
    }

    public class DemoWalkthroughStep
    {
        public string StepBadge { get; set; } = "";
        public string Headline { get; set; } = "";
        public string Detail { get; set; } = "";
        public string PrimaryHref { get; set; } = "";
        public string PrimaryLabel { get; set; } = "";
        public string NextRole { get; set; } = "";
        public string NextLabel { get; set; } = "";
    }

    public class DashboardSummaryItem
    {
        public string Icon { get; set; } = "";
        public string Text { get; set; } = "";
    }

    public class DashboardSummaryPanel
    {
        public string Title { get; set; } = "";
        public string MaterialIcon { get; set; } = "";
        public string MaterialIconColorClass { get; set; } = "";
        public string BadgeText { get; set; } = "";
        public string BadgeClasses { get; set; } = "";
        public string? ProgressLabel { get; set; }
        public string? ProgressText { get; set; }
        public int? ProgressPercent { get; set; }
        public List<DashboardSummaryItem> Items { get; set; } = new();
        public string? CtaLabel { get; set; }
        public string? CtaController { get; set; }
        public string? CtaAction { get; set; }
    }
}
