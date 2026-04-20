using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity;
using MimeKit;
using UserPortal.Models;

namespace UserPortal.Services
{
    /// <summary>
    /// Sends email notifications for ticket workflow events and account administration events.
    /// </summary>
    public class TicketNotificationService : ITicketNotificationService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IConfiguration _configuration;
        private readonly ILogger<TicketNotificationService> _logger;

        public TicketNotificationService(UserManager<ApplicationUser> userManager, IConfiguration configuration, ILogger<TicketNotificationService> logger)
        {
            _userManager = userManager;
            _configuration = configuration;
            _logger = logger;
        }

        /// <summary>
        /// Sends status-based notifications to the relevant user when a ticket state changes.
        /// </summary>
        public async Task NotifyStatusChanged(Ticket ticket, TicketStatus oldStatus, TicketStatus newStatus)
        {
            if (ticket == null) throw new ArgumentNullException(nameof(ticket));

            // Read email settings from configuration
            var emailSection = _configuration.GetSection("EmailSettings");
            var smtpServer = emailSection["SmtpServer"];
            var portStr = emailSection["Port"];
            var enableSslStr = emailSection["EnableSsl"];
            var senderName = emailSection["SenderName"];
            var senderEmail = emailSection["SenderEmail"];
            var username = emailSection["Username"];
            var password = emailSection["Password"];

            if (string.IsNullOrWhiteSpace(smtpServer) || string.IsNullOrWhiteSpace(senderEmail))
            {
                _logger.LogWarning("Email settings are not configured correctly. Skipping notifications.");
                return;
            }

            if (!int.TryParse(portStr, out var port)) port = 587;
            var enableSsl = bool.TryParse(enableSslStr, out var ssl) && ssl;

            // Helper to send a single email
            async Task SendEmailAsync(string toEmail, string toName, string subject, string body)
            {
                if (string.IsNullOrWhiteSpace(toEmail))
                {
                    _logger.LogWarning("Recipient email is empty; skipping email: {Subject}", subject);
                    return;
                }

                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(senderName ?? string.Empty, senderEmail));
                message.To.Add(new MailboxAddress(toName ?? toEmail, toEmail));
                message.Subject = subject;
                message.Body = new BodyBuilder { TextBody = body }.ToMessageBody();

                try
                {
                    using var client = new SmtpClient();
                    var secureOption = enableSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto;
                    await client.ConnectAsync(smtpServer, port, secureOption);

                    if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
                    {
                        await client.AuthenticateAsync(username, password);
                    }

                    await client.SendAsync(message);
                    await client.DisconnectAsync(true);

                    _logger.LogInformation("Email sent to {Recipient} ({Subject})", toEmail, subject);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send email to {Recipient} for ticket {TicketId}", toEmail, ticket.Id);
                }
            }

            // Build and send notifications depending on new status
            switch (newStatus)
            {
                case TicketStatus.AwaitingApproval:
                    {
                        // Notify the ticket creator (employee)
                        var employee = await _userManager.FindByIdAsync(ticket.CreatedById);
                        if (employee != null && !string.IsNullOrWhiteSpace(employee.Email))
                        {
                            var subject = $"Your ticket '{ticket.Title}' has been resolved";
                            var body = $"Hi {employee.Name},\n\n" +
                                       $"Your ticket '{ticket.Title}' has been marked as resolved.\n" +
                                       $"Resolution Date: {ticket.ResolutionDate?.ToString("g") ?? "N/A"}\n\n" +
                                       "Please check if it is in fact resolved.\n\n" +
                                       "Thanks,\nSupport Team";

                            await SendEmailAsync(employee.Email, employee.Name, subject, body);
                        }
                        else
                        {
                            _logger.LogDebug("No employee found or email empty for CreatedById={CreatedById}", ticket.CreatedById);
                        }

                        break;
                    }

                case TicketStatus.InProgress:
                    {
                        // Notify the assigned technician that work started
                        if (!string.IsNullOrWhiteSpace(ticket.TechnicianId))
                        {
                            var technician = await _userManager.FindByIdAsync(ticket.TechnicianId);
                            if (technician != null && !string.IsNullOrWhiteSpace(technician.Email))
                            {
                                var subject = $"Ticket '{ticket.Title}' is now in progress";
                                var body = $"Hi {technician.Name},\n\n" +
                                           $"Ticket '{ticket.Title}' (ID: {ticket.Id}) assigned to you is now in progress.\n" +
                                           $"Please update the work start/end times and status as you progress.\n\n" +
                                           "Thanks,\nSupport Team";

                                await SendEmailAsync(technician.Email, technician.Name, subject, body);
                            }
                            else
                            {
                                _logger.LogDebug("No technician found or email empty for TechnicianId={TechnicianId}", ticket.TechnicianId);
                            }
                        }

                        break;
                    }

                case TicketStatus.Pending:
                    {
                        // Notify employee that ticket is pending 
                        var lastPause = ticket.Pauses?.OrderByDescending(p => p.PauseStart).FirstOrDefault();
                        var reason = lastPause?.Reason ?? "Not provided";

                        var employee = ticket.CreatedBy;
                        if (employee == null && !string.IsNullOrWhiteSpace(ticket.TechnicianId))
                        {
                            employee = await _userManager.FindByIdAsync(ticket.TechnicianId);
                        }

                        if (employee != null && !string.IsNullOrWhiteSpace(employee.Email))
                        {
                            var subject = $"Ticket '{ticket.Title}' is pending";
                            var body = $"Hi {employee.Name},\n\n" +
                                       $"Ticket '{ticket.Title}' (ID: {ticket.Id}) has been paused.\n" +
                                       $"Reason: {reason}\n\n" +
                                       "We will notify you when work resumes.\n\n" +
                                       "Regards,\nSupport Team";
                            await SendEmailAsync(employee.Email, employee.Name, subject, body);
                        }
                        break;
                    }

                default:
                    _logger.LogDebug("No notification configured for status {Status}", newStatus);
                    break;
            }


        }
    
        /// <summary>
        /// Notifies the assigned technician when a ticket resolution is rejected.
        /// </summary>
        public async Task NotifyTicketRejected(Ticket ticket, string reason)
        {
            if (ticket == null) throw new ArgumentNullException(nameof(ticket));
            if (string.IsNullOrWhiteSpace(ticket.TechnicianId))
            {
                _logger.LogDebug("NotifyTicketRejected: ticket {TicketId} has no TechnicianId", ticket.Id);
                return;
            }

            var technician = ticket.Technician;
            if (technician == null)
                technician = await _userManager.FindByIdAsync(ticket.TechnicianId);

            if (technician == null || string.IsNullOrWhiteSpace(technician.Email))
            {
                _logger.LogDebug("NotifyTicketRejected: technician not found or no email for TechnicianId={TechnicianId}", ticket.TechnicianId);
                return;
            }

            // load email settings
            var emailSection = _configuration.GetSection("EmailSettings");
            var smtpServer = emailSection["SmtpServer"];
            if (string.IsNullOrWhiteSpace(smtpServer))
            {
                _logger.LogWarning("EmailSettings:SmtpServer not configured — skipping rejection notification.");
                return;
            }

            var port = int.TryParse(emailSection["Port"], out var p) ? p : 587;
            var enableSsl = bool.TryParse(emailSection["EnableSsl"], out var ssl) && ssl;
            var senderName = emailSection["SenderName"] ?? string.Empty;
            var senderEmail = emailSection["SenderEmail"] ?? string.Empty;
            var username = emailSection["Username"];
            var password = emailSection["Password"];

            var subject = $"Ticket '{ticket.Title}' rejected — now pending";
            var body = $"Hi {technician.Name},\n\n" +
                       $"The ticket '{ticket.Title}' (ID: {ticket.Id}) has been rejected during approval and is now in Pending status.\n\n" +
                       $"Reason for rejection:\n{reason}\n\n" +
                       "Please review and resume work when appropriate.\n\n" +
                       "Regards,\nSupport Team";

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(senderName, senderEmail));
            message.To.Add(new MailboxAddress(technician.Name ?? technician.Email, technician.Email));
            message.Subject = subject;
            message.Body = new BodyBuilder { TextBody = body }.ToMessageBody();

            try
            {
                using var client = new SmtpClient();
                var socketOption = enableSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto;
                await client.ConnectAsync(smtpServer, port, socketOption);

                if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
                {
                    await client.AuthenticateAsync(username, password);
                }

                await client.SendAsync(message);
                await client.DisconnectAsync(true);

                _logger.LogInformation("Rejection notification sent to {Email} for ticket {TicketId}", technician.Email, ticket.Id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send rejection notification for ticket {TicketId} to {Email}", ticket.Id, technician.Email);
            }
        }

        /// <summary>
        /// Sends onboarding credentials after an administrator creates a user account.
        /// </summary>
        public async Task SendAccountCreatedEmail(string email, string name, string password)
        {
            var emailSection = _configuration.GetSection("EmailSettings");

            var smtpServer = emailSection["SmtpServer"];
            var port = int.TryParse(emailSection["Port"], out var p) ? p : 587;
            var enableSsl = bool.TryParse(emailSection["EnableSsl"], out var ssl) && ssl;

            var senderName = emailSection["SenderName"];
            var senderEmail = emailSection["SenderEmail"];
            var username = emailSection["Username"];
            var passwordAuth = emailSection["Password"];

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(senderName, senderEmail));
            message.To.Add(new MailboxAddress(name ?? email, email));
            message.Subject = "Your Maintenance System Account";

            var body =
                $"Hello {name},\n\n" +
                $"An account has been created for you in the Maintenance System.\n\n" +
                $"Email: {email}\n" +
                $"Temporary Password: {password}\n\n" +
                $"Please log in and change your password.\n\n" +
                $"Regards,\nMaintenance Support Team";

            message.Body = new BodyBuilder { TextBody = body }.ToMessageBody();

            try
            {
                using var client = new SmtpClient();
                var socketOption = enableSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto;

                await client.ConnectAsync(smtpServer, port, socketOption);

                if (!string.IsNullOrWhiteSpace(username))
                {
                    await client.AuthenticateAsync(username, passwordAuth);
                }

                await client.SendAsync(message);
                await client.DisconnectAsync(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send account email to {Email}", email);
            }
        }

        /// <summary>
        /// Sends an administrative notification that a user account was deactivated.
        /// </summary>
        public async Task NotifyUserDeactivated(ApplicationUser user)
        {
            var emailSection = _configuration.GetSection("EmailSettings");
            var smtpServer = emailSection["SmtpServer"];
            var port = int.TryParse(emailSection["Port"], out var p) ? p : 587;
            var enableSsl = bool.TryParse(emailSection["EnableSsl"], out var ssl) && ssl;
            var senderName = emailSection["SenderName"];
            var senderEmail = emailSection["SenderEmail"];
            var username = emailSection["Username"];
            var password = emailSection["Password"];

            var adminEmail = senderEmail; // send to admin email configured in settings

            var subject = $"User Deactivated: {user.Name}";
            var body =
                $"Hello,\n\n" +
                $"The following user has been deactivated in the Maintenance System:\n\n" +
                $"Name: {user.Name}\n" +
                $"Email: {user.Email}\n" +
                $"Employee Number: {user.EmployeeNumber}\n" +
                $"Department: {user.Department}\n\n" +
                $"Date: {DateTime.Now:g}\n\n" +
                $"Regards,\nMaintenance System";

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(senderName, senderEmail));
            message.To.Add(new MailboxAddress("Admin", adminEmail));
            message.Subject = subject;
            message.Body = new BodyBuilder { TextBody = body }.ToMessageBody();

            using var client = new SmtpClient();
            var socketOption = enableSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto;

            await client.ConnectAsync(smtpServer, port, socketOption);

            if (!string.IsNullOrWhiteSpace(username))
                await client.AuthenticateAsync(username, password);

            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
    }
}