using LibraryManagementSystem.Interfaces;
using Microsoft.Extensions.Logging;

namespace LibraryManagementSystem.Services
{
    public class LoggingNotificationService : INotificationService
    {
        private readonly ILogger<LoggingNotificationService> logger;

        public LoggingNotificationService(ILogger<LoggingNotificationService> logger)
        {
            this.logger = logger;
        }

        public Task NotifyOverdueAsync(string? memberEmail, string memberName, string bookTitle, DateTime dueDateUtc, CancellationToken ct = default)
        {
            logger.LogInformation(
                "Overdue notice: member {MemberName} ({MemberEmail}) has '{BookTitle}' overdue since {DueDate:u}.",
                memberName, memberEmail ?? "no email", bookTitle, dueDateUtc);
            return Task.CompletedTask;
        }

        public Task NotifyDueSoonAsync(string? memberEmail, string memberName, string bookTitle, DateTime dueDateUtc, CancellationToken ct = default)
        {
            logger.LogInformation(
                "Due soon reminder: member {MemberName} ({MemberEmail}) must return '{BookTitle}' by {DueDate:u}.",
                memberName, memberEmail ?? "no email", bookTitle, dueDateUtc);
            return Task.CompletedTask;
        }

        public Task NotifyReservationReadyAsync(string? memberEmail, string memberName, string bookTitle, DateTime expiresAtUtc, CancellationToken ct = default)
        {
            logger.LogInformation(
                "Reservation ready: member {MemberName} ({MemberEmail}) can pick up '{BookTitle}' until {ExpiresAt:u}.",
                memberName, memberEmail ?? "no email", bookTitle, expiresAtUtc);
            return Task.CompletedTask;
        }

        public Task SendPasswordResetLinkAsync(string email, string resetUrl, CancellationToken ct = default)
        {
            logger.LogInformation("Password reset link generated for {Email}.", email);
            return Task.CompletedTask;
        }
    }
}
