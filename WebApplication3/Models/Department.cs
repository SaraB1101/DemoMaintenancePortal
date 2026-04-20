using Microsoft.Build.Framework;

namespace UserPortal.Models
{
    /// <summary>
    /// Catalog entity for classifying users by department.
    /// </summary>
    public class Department
    {
        public int Id { get; set; }

        [Required]
        public string Name { get; set; }
    }
}
