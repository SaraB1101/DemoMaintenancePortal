using System.ComponentModel.DataAnnotations.Schema;

namespace UserPortal.Models
{
    /// <summary>
    /// Lightweight projection for paged user listing in the admin UI.
    /// </summary>
    public class UserListViewModel
    {
        public string Id { get; set; }

        public string Name { get; set; }

        public string Email { get; set; }

        public string EmployeeId { get; set; }

        public string Role { get; set; }

        public bool IsActive { get; set; }
        public string EmployeeNumber { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastUpdatedAt { get; set; }
        public string? CompanyName { get; set; }

        public string? Country { get; set; }
    }
}