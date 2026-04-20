using UserPortal.Models;

namespace UserPortal.Services
{
    /// <summary>
    /// Contract for ticket and user lifecycle email notifications.
    /// </summary>
    public interface ITicketNotificationService
    {
        Task NotifyStatusChanged(Ticket ticket, TicketStatus oldStatus, TicketStatus newStatus);
        Task NotifyTicketRejected(Ticket ticket, string reason);
        Task SendAccountCreatedEmail(string email, string name, string password);
        Task NotifyUserDeactivated(ApplicationUser user);
    }
}
