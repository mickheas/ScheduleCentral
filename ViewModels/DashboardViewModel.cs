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
    }
}
