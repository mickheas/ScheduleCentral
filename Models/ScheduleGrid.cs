using System.ComponentModel.DataAnnotations;

namespace ScheduleCentral.Models
{
    public class ScheduleGrid : ITenantScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }

        [Required]
        public int SectionId { get; set; }
        public Section Section { get; set; } = null!;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
