using System.Collections.Generic;

namespace ScheduleCentral.Models.ViewModels
{
    public class AnalyticsDashboardViewModel
    {
        public string AcademicYear { get; set; } = "";
        public string Semester { get; set; } = "";

        public List<string> AcademicYears { get; set; } = new();
        public List<string> Semesters { get; set; } = new();

        public string PrimaryRole { get; set; } = "";
        public string? ScopeDepartment { get; set; }

        public int TotalOfferings { get; set; }
        public int ApprovedOfferings { get; set; }
        public int RejectedOfferings { get; set; }
        public int SubmittedOfferings { get; set; }
        public int DraftOfferings { get; set; }
        public double RejectionRatePercent { get; set; }

        public int TotalMeetings { get; set; }
        public int RoomsUsed { get; set; }
        public int InstructorsUsed { get; set; }
        public double RoomUtilizationPercent { get; set; }

        public int ScheduleChanges { get; set; }
        public double ChangesPerMeeting { get; set; }

        public int MyMeetings { get; set; }
        public int MyScheduledSlots { get; set; }
        public int MyAvailableHours { get; set; }
        public double MyLoadUtilizationPercent { get; set; }
        public int MySwapRequestsCount { get; set; }

        // Role-specific KPI metrics
        public int DepartmentsCount { get; set; }
        public int PublishedSectionsCount { get; set; }
        public int PendingScheduleApprovals { get; set; }
        public int ApprovedPublicationsCount { get; set; }
        public int TotalSwapRequests { get; set; }
        public int PendingSwapRequests { get; set; }
        public int TotalUsers { get; set; }
        public int PendingUserApprovals { get; set; }
        public int DepartmentTotalInstructors { get; set; }
        public int DepartmentTotalCourses { get; set; }

        // Chart data JSON payloads
        public string OfferingsStatusLabelsJson { get; set; } = "[]";
        public string OfferingsStatusDataJson { get; set; } = "[]";

        public string TopRoomsLabelsJson { get; set; } = "[]";
        public string TopRoomsDataJson { get; set; } = "[]";

        public string ChangesOverTimeLabelsJson { get; set; } = "[]";
        public string ChangesOverTimeDataJson { get; set; } = "[]";

        public string MeetingsByDayLabelsJson { get; set; } = "[]";
        public string MeetingsByDayDataJson { get; set; } = "[]";

        public string MeetingsByDepartmentLabelsJson { get; set; } = "[]";
        public string MeetingsByDepartmentDataJson { get; set; } = "[]";

        public string UserRolesLabelsJson { get; set; } = "[]";
        public string UserRolesDataJson { get; set; } = "[]";

        public string RoomTypesLabelsJson { get; set; } = "[]";
        public string RoomTypesDataJson { get; set; } = "[]";

        public string ProgramSplitLabelsJson { get; set; } = "[]";
        public string ProgramSplitDataJson { get; set; } = "[]";

        public string InstructorCoursesLabelsJson { get; set; } = "[]";
        public string InstructorCoursesDataJson { get; set; } = "[]";

        public string InstructorWorkloadLabelsJson { get; set; } = "[]";
        public string InstructorWorkloadDataJson { get; set; } = "[]";

        // Role-scoped UI cards & chart definitions
        public string Heading { get; set; } = "Analytics";
        public List<AnalyticsKpiCard> KpiCards { get; set; } = new();
        public List<AnalyticsChartConfig> Charts { get; set; } = new();
        public string ChartsPayloadJson { get; set; } = "[]";
    }

    public class AnalyticsKpiCard
    {
        public string Title { get; set; } = "";
        public string Value { get; set; } = "";
        public string Subtitle { get; set; } = "";
        public string Icon { get; set; } = "";
        public string AccentColor { get; set; } = "#018ee5";
        public string BadgeBgRgba { get; set; } = "rgba(99, 102, 241, 0.1)";
    }

    public class AnalyticsChartConfig
    {
        public string CanvasId { get; set; } = "";
        public string Title { get; set; } = "";
        public string Type { get; set; } = "bar";
        public string SeriesLabel { get; set; } = "";
        public List<string> Labels { get; set; } = new();
        public List<int> Data { get; set; } = new();
        public string[]? Colors { get; set; }
        public string ColorStart { get; set; } = "#9ec5fe";
        public string ColorEnd { get; set; } = "#018ee5";
        public string EmptyMessage { get; set; } = "No data available.";
    }
}
