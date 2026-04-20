using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace UserPortal.Models
{
    /// <summary>
    /// Company entity used to partition users and ticket visibility by organization/country.
    /// </summary>
    public class Company
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        public ICollection<ApplicationUser>? Users { get; set; }

        [Required(ErrorMessage = "Country is required")]
        public string Country { get; set; }

        [Required(ErrorMessage = "Address is required")]
        [StringLength(200)]
        public string Address { get; set; } = string.Empty;

        [Required(ErrorMessage = "Taxpayer number is required")]
        [Display(Name = "Taxpayer Number")]
        [RegularExpression(@"^\d+$", ErrorMessage = "Only numbers are allowed")]
        [StringLength(9, MinimumLength = 9, ErrorMessage = "Must be exactly 9 digits")]
        public string TaxpayerNumber { get; set; } = string.Empty;
    }
}