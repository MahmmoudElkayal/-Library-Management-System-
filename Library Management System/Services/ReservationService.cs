using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Options;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Services
{
    public class ReservationService : IReservationService
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly LibrarySettings settings;
        private readonly INotificationService notificationService;
        private readonly ILogger<ReservationService> logger;

        public ReservationService(
            IUnitOfWork unitOfWork,
            IOptions<LibrarySettings> settings,
            INotificationService notificationService,
            ILogger<ReservationService> logger)
        {
            this.unitOfWork = unitOfWork;
            this.settings = settings.Value;
            this.notificationService = notificationService;
            this.logger = logger;
        }

        public async Task<MyReservationsViewModel> GetMemberReservationsAsync(string memberId)
        {
            var reservations = await unitOfWork.Reservations.GetByMemberIdAsync(memberId);
            return new MyReservationsViewModel
            {
                Reservations = reservations.Select(MapReservation).ToList()
            };
        }

        public async Task<AdminReservationsViewModel> GetAllReservationsAsync()
        {
            var reservations = await unitOfWork.Reservations.GetAllWithDetailsAsync();
            return new AdminReservationsViewModel
            {
                Reservations = reservations.Select(MapReservation).ToList()
            };
        }

        public async Task<ServiceResult> ReserveBookAsync(int bookId, string memberId)
        {
            var book = await unitOfWork.Books.GetByIdAsync(bookId);
            if (book == null)
            {
                return ServiceResult.Fail("Selected book was not found.");
            }

            if (book.IsArchived)
            {
                return ServiceResult.Fail("This book is archived and cannot be reserved.");
            }

            if (book.AvailableCopies > 0)
            {
                return ServiceResult.Fail("This book is currently available. Please request a borrow instead.");
            }

            if (await unitOfWork.Borrows.HasActiveOrPendingBorrowAsync(bookId, memberId))
            {
                return ServiceResult.Fail("You already have a pending or active borrow for this book.");
            }

            if (await unitOfWork.Reservations.HasActiveReservationAsync(bookId, memberId))
            {
                return ServiceResult.Fail("You already have an active reservation for this book.");
            }

            if (settings.BlockBorrowIfUnpaidFines && await unitOfWork.Fines.HasUnpaidFinesAsync(memberId))
            {
                return ServiceResult.Fail("You have unpaid fines. Please settle your fines before reserving books.");
            }

            var reservation = new BookReservation
            {
                BookId = bookId,
                MemberId = memberId,
                ReservedAtUtc = DateTime.UtcNow,
                Status = ReservationStatus.Active
            };

            await unitOfWork.Reservations.AddAsync(reservation);
            await unitOfWork.SaveChangesAsync();

            logger.LogInformation(
                "Member {MemberId} joined the waitlist for book {BookId}.",
                memberId, bookId);
            return ServiceResult.Ok("You have joined the waitlist. You will be notified when a copy becomes available.");
        }

        public async Task<ServiceResult> CancelReservationAsync(int reservationId, string memberId)
        {
            var reservation = await unitOfWork.Reservations.GetByIdAsync(reservationId);
            if (reservation == null)
            {
                return ServiceResult.NotFound("Reservation not found.");
            }

            if (!string.Equals(reservation.MemberId, memberId, StringComparison.Ordinal))
            {
                return ServiceResult.Fail("You can only cancel your own reservations.");
            }

            if (reservation.Status != ReservationStatus.Active)
            {
                return ServiceResult.Fail("Only active reservations can be cancelled.");
            }

            bool hadHold = reservation.ExpiresAtUtc.HasValue;
            reservation.Status = ReservationStatus.Cancelled;

            try
            {
                await unitOfWork.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(ex, "Concurrency conflict while cancelling reservation {ReservationId}.", reservationId);
                return ServiceResult.Fail("A concurrent update occurred on this reservation. Please try again.");
            }

            if (hadHold)
            {
                await PromoteNextReservationIfAvailableAsync(reservation.BookId);
            }

            logger.LogInformation(
                "Member {MemberId} cancelled reservation {ReservationId}.",
                memberId, reservationId);
            return ServiceResult.Ok("Reservation cancelled.");
        }

        public async Task<ServiceResult> AdminExpireOrCancelAsync(int reservationId)
        {
            var reservation = await unitOfWork.Reservations.GetByIdAsync(reservationId);
            if (reservation == null)
            {
                return ServiceResult.NotFound("Reservation not found.");
            }

            if (reservation.Status != ReservationStatus.Active)
            {
                return ServiceResult.Fail("Only active reservations can be cancelled.");
            }

            bool hadHold = reservation.ExpiresAtUtc.HasValue;
            reservation.Status = ReservationStatus.Cancelled;

            try
            {
                await unitOfWork.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(ex, "Concurrency conflict while admin-cancelling reservation {ReservationId}.", reservationId);
                return ServiceResult.Fail("A concurrent update occurred on this reservation. Please try again.");
            }

            if (hadHold)
            {
                await PromoteNextReservationIfAvailableAsync(reservation.BookId);
            }

            logger.LogInformation("Admin cancelled reservation {ReservationId}.", reservationId);
            return ServiceResult.Ok("Reservation cancelled.");
        }

        private async Task PromoteNextReservationIfAvailableAsync(int bookId)
        {
            var book = await unitOfWork.Books.GetByIdAsync(bookId);
            if (book == null || book.IsArchived || book.AvailableCopies <= 0)
            {
                return;
            }

            BookReservation? nextReservation;
            try
            {
                nextReservation = await unitOfWork.Reservations.GetNextActiveForBookAsync(bookId);
                if (nextReservation == null)
                {
                    return;
                }

                int holdHours = Math.Max(1, settings.ReservationHoldHours);
                nextReservation.ExpiresAtUtc = DateTime.UtcNow.AddHours(holdHours);
                await unitOfWork.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(
                    ex,
                    "Concurrency conflict while promoting next reservation for book {BookId}.",
                    bookId);
                return;
            }

            try
            {
                await notificationService.NotifyReservationReadyAsync(
                    nextReservation.Member?.Email,
                    nextReservation.Member?.UserName ?? nextReservation.MemberId,
                    nextReservation.Book?.Title ?? "Unknown book",
                    nextReservation.ExpiresAtUtc!.Value);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Failed to send reservation-ready notification for reservation {ReservationId}.",
                    nextReservation.Id);
            }
        }

        private static ReservationListItemViewModel MapReservation(BookReservation reservation) =>
            new()
            {
                Id = reservation.Id,
                BookId = reservation.BookId,
                BookTitle = reservation.Book?.Title ?? string.Empty,
                MemberId = reservation.MemberId,
                MemberName = reservation.Member?.UserName ?? reservation.MemberId,
                ReservedAtUtc = reservation.ReservedAtUtc,
                ExpiresAtUtc = reservation.ExpiresAtUtc,
                Status = reservation.Status
            };
    }
}
