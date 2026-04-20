namespace UserPortal.Models
{
    /// <summary>
    /// Read model for presenting detailed user profile data in administration screens.
    /// </summary>
    public class UserDetailsViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string EmployeeId { get; set; } = string.Empty;
        public string EmployeeNumber { get; set; } = string.Empty;
        public string Department { get; set; }
        public string Gender { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public string Role { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }

        public DateTime? LastUpdatedAt { get; set; }
        public string TaxpayerNumber { get; set; }

        public string CompanyName { get; set; }
        public string? Country { get; set; }
    }
}