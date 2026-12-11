using System.ComponentModel.DataAnnotations;

namespace ScheduleCentral.Models.ViewModels
{
    public class InstitutionAccessViewModel
    {
        [Required(ErrorMessage = "Institution Code is required.")]
        [StringLength(40)]
        [Display(Name = "Institution Code")]
        public string Code { get; set; } = "";

        [Required(ErrorMessage = "Workspace Passcode is required.")]
        [DataType(DataType.Password)]
        [Display(Name = "Workspace Passcode")]
        public string Passcode { get; set; } = "";

        public string? ReturnUrl { get; set; }
    }

    public class InstitutionRegisterViewModel
    {
        [Required(ErrorMessage = "Institution name is required.")]
        [StringLength(150)]
        [Display(Name = "Institution Name")]
        public string InstitutionName { get; set; } = "";

        [Required(ErrorMessage = "Institution code is required.")]
        [StringLength(40, MinimumLength = 3)]
        [RegularExpression(@"^[A-Za-z0-9][A-Za-z0-9\-_]*$", ErrorMessage = "Use letters, numbers, hyphens, or underscores only.")]
        [Display(Name = "Institution Code (ID)")]
        public string InstitutionCode { get; set; } = "";

        [EmailAddress]
        [StringLength(150)]
        [Display(Name = "Institution Contact Email")]
        public string? ContactEmail { get; set; }

        [Required(ErrorMessage = "Workspace passcode is required.")]
        [StringLength(100, MinimumLength = 6)]
        [DataType(DataType.Password)]
        [Display(Name = "Workspace Passcode")]
        public string WorkspacePasscode { get; set; } = "";

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(WorkspacePasscode), ErrorMessage = "Workspace passcodes do not match.")]
        [Display(Name = "Confirm Workspace Passcode")]
        public string ConfirmWorkspacePasscode { get; set; } = "";

        [Required(ErrorMessage = "Admin first name is required.")]
        [StringLength(100)]
        [Display(Name = "Admin First Name")]
        public string AdminFirstName { get; set; } = "";

        [Required(ErrorMessage = "Admin last name is required.")]
        [StringLength(100)]
        [Display(Name = "Admin Last Name")]
        public string AdminLastName { get; set; } = "";

        [Required(ErrorMessage = "Admin email is required.")]
        [EmailAddress]
        [Display(Name = "Admin Email")]
        public string AdminEmail { get; set; } = "";

        [Required(ErrorMessage = "Admin password is required.")]
        [StringLength(100, MinimumLength = 6)]
        [DataType(DataType.Password)]
        [Display(Name = "Admin Password")]
        public string AdminPassword { get; set; } = "";

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(AdminPassword), ErrorMessage = "Admin passwords do not match.")]
        [Display(Name = "Confirm Admin Password")]
        public string ConfirmAdminPassword { get; set; } = "";
    }

    public class PlatformTenantSummaryViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Code { get; set; } = "";
        public string? ContactEmail { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public int UserCount { get; set; }
        public int DepartmentCount { get; set; }
        public int CourseCount { get; set; }
        public int OfferingCount { get; set; }
    }
}
