using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace ScheduleCentral.Models
{
    public class Institution
    {
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = "";

        [Required]
        [StringLength(40)]
        public string Code { get; set; } = "";

        [Required]
        public string WorkspacePasscodeHash { get; set; } = "";

        [EmailAddress]
        [StringLength(150)]
        public string? ContactEmail { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public List<ApplicationUser> Users { get; set; } = new();
    }
}
