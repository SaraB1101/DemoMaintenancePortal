namespace UserPortal.Models
{
    /// <summary>
    /// Comment-like entry attached to a ticket for collaboration and audit history.
    /// </summary>
    public class TicketObservation
    {
        public int Id { get; set; }

        public int TicketId { get; set; }
        public Ticket Ticket { get; set; }

        public string UserId { get; set; }
        public ApplicationUser User { get; set; }

        public string Message { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
