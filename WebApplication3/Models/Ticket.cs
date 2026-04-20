using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.ComponentModel.DataAnnotations;
using System.Reflection.Metadata;

namespace UserPortal.Models
{
    /// <summary>
    /// Main work-order entity representing a maintenance ticket through its lifecycle.
    /// </summary>
    public class Ticket
    {
        public int Id { get; set; }

        [Required]
        [Display(Name = "Title")]
        public string Title { get; set; }

        [Required]
        [Display(Name = "Description")]
        public string Description { get; set; }

        [Display(Name = "Employee")]
        [BindNever]
        [ScaffoldColumn(false)]
        public string? CreatedById { get; set; } = null!;
        public ApplicationUser? CreatedBy { get; set; }
  

        [Display(Name ="Technician")]
        public string? TechnicianId { get; set; }
        public ApplicationUser? Technician { get; set; }


        [Display(Name = "Equipment")]
        public string? Equipment {  get; set; }

        [Required]
        [Display(Name = "Request Date")]
        public DateTime RequestDate { get; set; }

        [Display(Name = "Breakdown Date")]
        public DateTime? BreakdownDate { get; set; }

        [Display(Name = "Resolution Date")]
        public DateTime? ResolutionDate {  get; set; }

        [Display(Name = "Required Resolution Date")]
        public DateTime? RequiredResolutionDate { get; set; }

        [Display(Name = "Status")]
        public TicketStatus Status { get; set; }

        [Display(Name = "Ticket Type")]
        public TicketType Type { get; set; }

        public DateTime? WorkStartDate { get; set; }
        public DateTime? WorkEndDate {  get; set; }
        public ICollection<TicketPause> Pauses { get; set; } = new List<TicketPause>();
        public string? TechnicianNotes { get; set; }

        public string? RejectionReason { get; set; }

        public DateTime? ApprovalDate { get; set; }
        public ICollection<TicketObservation> Observations { get; set; } = new List<TicketObservation>();

        [BindNever]
        [ScaffoldColumn(false)]
        public int CompanyId { get; set; }

        [BindNever]
        [ScaffoldColumn(false)]
        public Company? Company { get; set; }

        public DateTime? PlannedDate { get; set; }
        public double? PlannedTime { get; set; }

        public TicketCriticality Criticality { get; set; }

    }
}
