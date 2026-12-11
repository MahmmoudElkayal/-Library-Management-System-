namespace LibraryManagementSystem.Interfaces
{
    public interface INotificationService
    {
        Task NotifyOverdueAsync(string? memberEmail, string memberName, string bookTitle, DateTime dueDateUtc, CancellationToken ct = default);
        Task NotifyDueSoonAsync(string? memberEmail, string memberName, string bookTitle, DateTime dueDateUtc, CancellationToken ct = default);
        Task NotifyReservationReadyAsync(string? memberEmail, string memberName, string bookTitle, DateTime expiresAtUtc, CancellationToken ct = default);
        Task SendPasswordResetLinkAsync(string email, string resetUrl, CancellationToken ct = default);
    }
}
