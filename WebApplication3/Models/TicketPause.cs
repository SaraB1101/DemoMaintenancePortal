namespace UserPortal.Models
{
    /// <summary>
    /// Tracks pause intervals and reasons while a ticket is temporarily pending.
    /// </summary>
    public class TicketPause
    {
        public int Id { get; set; }

        public int TicketId { get; set; }
        public Ticket Ticket { get; set; }

        public DateTime PauseStart { get; set; }
        public DateTime? ResumeDate { get; set; }

        public string Reason { get; set; }
    }
}
