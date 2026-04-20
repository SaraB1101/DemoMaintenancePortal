namespace UserPortal.ViewModels
{
    /// <summary>
    /// Input model for editing the reason text of an open ticket pause.
    /// </summary>
    public class EditPauseReasonViewModel
    {
        public int TicketId { get; set; }
        public int PauseId { get; set; }

        public string Reason { get; set; }
    }
}
