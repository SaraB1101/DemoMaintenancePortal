using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UserPortal.Models
{
    /// <summary>
    /// Extends Identity user with business fields used by ticket and admin modules.
    /// </summary>
    public class ApplicationUser : IdentityUser
    {

        [Required]
        [Display(Name = "Name")]
        public string Name { get; set; }

        [Required]
        [Display(Name = "Employee ID")]
        public string EmployeeId { get; set; }

        [Display(Name= "Department")]
        public int? DepartmentId { get; set; }
        public Department? Department { get; set; }

        public bool IsActive { get; set; } = true;

        [Required]
        public string EmployeeNumber { get; set; }

        [Required]
        public string Gender { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastUpdatedAt { get; set; }

        [RegularExpression(@"^\d+$", ErrorMessage = "Only numbers are allowed")]
        [StringLength(9, MinimumLength = 9, ErrorMessage = "Must be exactly 9 digits")]
        public string? TaxpayerNumber { get; set; }

        public int? CompanyId { get; set; }

        public Company? Company { get; set; }

        [NotMapped]
        public string Country => Company?.Country ?? "Unknown";

    }
}
