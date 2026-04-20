using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace UserPortal.Models
{
    /// <summary>
    /// Input model used by administrators to create or edit user accounts.
    /// </summary>
    public class CreateUserViewModel
    {
        [Required(ErrorMessage = "Name is required")]
        public string Name { get; set; }

        [EmailAddress(ErrorMessage = "Invalid email format")]
        public string? Email { get; set; }

        public string? EmployeeId { get; set; }

        [Required(ErrorMessage = "Department is required")]
        public int? DepartmentId { get; set; }

        [Required(ErrorMessage = "Role is required")]
        public string Role { get; set; }

        [Required(ErrorMessage = "Employee Number is required")]
        [StringLength(20, ErrorMessage = "Max 20 characters")]
        public string EmployeeNumber { get; set; }

        [Required(ErrorMessage = "Gender is required")]
        public string Gender { get; set; }

        [Required(ErrorMessage = "Taxpayer Number is required")]
        [RegularExpression(@"^\d{9}$", ErrorMessage = "Taxpayer Number must be exactly 9 digits")]
        public string? TaxpayerNumber { get; set; }

        [Required(ErrorMessage = "Company is required")]
        public int? CompanyId { get; set; }
    }
}
