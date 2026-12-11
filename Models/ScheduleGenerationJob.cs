using System;

namespace ScheduleCentral.Models
{
    public enum ScheduleJobStatus
    {
        Queued = 0,
        Running = 1,
        Succeeded = 2,
        Failed = 3
    }

    public class ScheduleGenerationJob
    {
        public Guid JobId { get; set; } = Guid.NewGuid();
        public int InstitutionId { get; set; }
        public string AcademicYear { get; set; } = "";
        public string Semester { get; set; } = "";
        public string? RequestedByUserId { get; set; }
        public string? RequestedByEmail { get; set; }
        public bool IsDemo { get; set; }
        public string? DemoSessionId { get; set; }

        public ScheduleJobStatus Status { get; set; } = ScheduleJobStatus.Queued;
        public DateTime QueuedAtUtc { get; set; } = DateTime.UtcNow;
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
