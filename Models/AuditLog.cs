using System;
using System.ComponentModel.DataAnnotations;

namespace ScheduleCentral.Models
{
    public class AuditLog : ITenantScoped
    {
        public int Id { get; set; }

        public int InstitutionId { get; set; }

        public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

        [StringLength(450)]
        public string? ActorUserId { get; set; }

        [StringLength(256)]
        public string? ActorEmail { get; set; }

        [StringLength(150)]
        public string? ActorName { get; set; }

        [StringLength(80)]
        public string? ActorRole { get; set; }

        [Required]
        [StringLength(64)]
        public string Category { get; set; } = "";

        [Required]
        [StringLength(96)]
        public string Action { get; set; } = "";

        [StringLength(96)]
        public string? EntityType { get; set; }

        [StringLength(96)]
        public string? EntityId { get; set; }

        [Required]
        [StringLength(600)]
        public string Summary { get; set; } = "";

        public string? DetailsJson { get; set; }

        [StringLength(64)]
        public string? IpAddress { get; set; }
    }
}
