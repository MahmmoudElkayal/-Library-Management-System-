using LibraryManagementSystem.Helpers;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Services
{
    public class OverdueNotificationBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory scopeFactory;
        private readonly LibrarySettings settings;
        private readonly ILogger<OverdueNotificationBackgroundService> logger;

        public OverdueNotificationBackgroundService(
            IServiceScopeFactory scopeFactory,
            IOptions<LibrarySettings> settings,
            ILogger<OverdueNotificationBackgroundService> logger)
        {
            this.scopeFactory = scopeFactory;
            this.settings = settings.Value;
            this.logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!settings.EnableOverdueBackgroundJob)
            {
                logger.LogInformation("Overdue notification background job is disabled by configuration.");
                return;
            }

            int intervalMinutes = Math.Max(1, settings.OverdueCheckIntervalMinutes);
            logger.LogInformation(
                "Overdue notification background job started with a {IntervalMinutes} minute interval.",
                intervalMinutes);

            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    await RunNotificationTickAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                logger.LogInformation("Overdue notification background job is stopping.");
            }
        }

        private async Task RunNotificationTickAsync(CancellationToken stoppingToken)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var notificationService = scope.ServiceProvider.GetRequiredService<INotificationService>();

                var overdueBorrows = await unitOfWork.Borrows.GetUnnotifiedOverdueBorrowsAsync(settings.LoanPeriodDays);
                foreach (var record in overdueBorrows)
                {
                    var dueDateUtc = record.DueDate?.EnsureUtc()
                        ?? record.BorrowDate?.EnsureUtc().AddDays(settings.LoanPeriodDays)
                        ?? DateTime.UtcNow;

                    try
                    {
                        await notificationService.NotifyOverdueAsync(
                            record.Member?.Email,
                            record.Member?.UserName ?? record.MemberId,
                            record.Book?.Title ?? "Unknown book",
                            dueDateUtc,
                            stoppingToken);

                        record.OverdueNotificationSent = true;
                        await unitOfWork.SaveChangesAsync(stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        record.OverdueNotificationSent = false;
                        logger.LogError(ex, "Failed to process overdue notification for borrow record {RecordId}.", record.Id);
                    }
                }

                var dueSoonBorrows = await unitOfWork.Borrows.GetUnnotifiedDueSoonBorrowsAsync(
                    settings.LoanPeriodDays,
                    settings.DueSoonReminderHours);
                foreach (var record in dueSoonBorrows)
                {
                    var dueDateUtc = record.DueDate?.EnsureUtc()
                        ?? record.BorrowDate?.EnsureUtc().AddDays(settings.LoanPeriodDays)
                        ?? DateTime.UtcNow;

                    try
                    {
                        await notificationService.NotifyDueSoonAsync(
                            record.Member?.Email,
                            record.Member?.UserName ?? record.MemberId,
                            record.Book?.Title ?? "Unknown book",
                            dueDateUtc,
                            stoppingToken);

                        record.DueSoonNotificationSent = true;
                        await unitOfWork.SaveChangesAsync(stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        record.DueSoonNotificationSent = false;
                        logger.LogError(ex, "Failed to process due-soon reminder for borrow record {RecordId}.", record.Id);
                    }
                }

                var expiredReservations = await unitOfWork.Reservations.GetExpiredActiveReservationsAsync(DateTime.UtcNow);
                foreach (var reservation in expiredReservations)
                {
                    bool expiredSaved = false;
                    try
                    {
                        reservation.Status = ReservationStatus.Expired;
                        await unitOfWork.SaveChangesAsync(stoppingToken);
                        expiredSaved = true;

                        var book = await unitOfWork.Books.GetByIdAsync(reservation.BookId);
                        if (book != null && !book.IsArchived && book.AvailableCopies > 0)
                        {
                            var nextReservation = await unitOfWork.Reservations.GetNextActiveForBookAsync(reservation.BookId);
                            if (nextReservation != null)
                            {
                                int holdHours = Math.Max(1, settings.ReservationHoldHours);
                                nextReservation.ExpiresAtUtc = DateTime.UtcNow.AddHours(holdHours);
                                await unitOfWork.SaveChangesAsync(stoppingToken);

                                try
                                {
                                    await notificationService.NotifyReservationReadyAsync(
                                        nextReservation.Member?.Email,
                                        nextReservation.Member?.UserName ?? nextReservation.MemberId,
                                        nextReservation.Book?.Title ?? "Unknown book",
                                        nextReservation.ExpiresAtUtc.Value,
                                        stoppingToken);
                                }
                                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                                {
                                    throw;
                                }
                                catch (Exception notifyEx)
                                {
                                    logger.LogError(notifyEx, "Failed to notify promoted reservation {ReservationId}.", nextReservation.Id);
                                }
                            }
                        }
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        if (!expiredSaved && reservation.Status == ReservationStatus.Expired)
                        {
                            reservation.Status = ReservationStatus.Active;
                        }
                        logger.LogError(ex, "Failed to expire or promote reservation {ReservationId}.", reservation.Id);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "An error occurred while processing overdue notifications.");
            }
        }
    }
}
