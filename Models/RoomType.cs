using System.ComponentModel.DataAnnotations;

namespace ScheduleCentral.Models
{
    public class RoomType : ITenantScoped
    {
        public int Id { get; set; }
        public int InstitutionId { get; set; }
        
        [Required]
        [Display(Name = "Type Name")]
        public string Name { get; set; } // e.g., "Lecture Hall", "Design Studio"
        
        public string? Description { get; set; }
    }
}