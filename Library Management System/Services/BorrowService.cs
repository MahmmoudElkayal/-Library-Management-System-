using LibraryManagementSystem.Helpers;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Services
{
    public class BorrowService : IBorrowService
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly LibrarySettings settings;
        private readonly UserManager<LibraryMember> userManager;
        private readonly ILogger<BorrowService> logger;

        public BorrowService(
            IUnitOfWork unitOfWork,
            IOptions<LibrarySettings> settings,
            UserManager<LibraryMember> userManager,
            ILogger<BorrowService> logger)
        {
            this.unitOfWork = unitOfWork;
            this.settings = settings.Value;
            this.userManager = userManager;
            this.logger = logger;
        }

        public async Task<ServiceResult> RequestBookAsync(int bookId, string memberId)
        {
            var book = await unitOfWork.Books.GetByIdAsync(bookId);
            if (book == null)
            {
                return ServiceResult.Fail("Selected book was not found.");
            }

            if (book.AvailableCopies <= 0)
            {
                return ServiceResult.Fail("This book currently has no available copies.");
            }

            if (settings.BlockBorrowIfUnpaidFines && await unitOfWork.Fines.HasUnpaidFinesAsync(memberId))
            {
                return ServiceResult.Fail("You have unpaid fines. Please settle your fines before requesting new books.");
            }

            if (await unitOfWork.Borrows.HasActiveOrPendingBorrowAsync(bookId, memberId))
            {
                return ServiceResult.Fail("You already have a pending or active borrow for this book.");
            }

            if (await unitOfWork.Borrows.GetActiveOrPendingCountForMemberAsync(memberId) >= settings.MaxActiveBorrowsPerMember)
            {
                return ServiceResult.Fail($"You have reached the maximum limit of {settings.MaxActiveBorrowsPerMember} active/pending borrows.");
            }

            var record = new BorrowRecord
            {
                BookId = bookId,
                MemberId = memberId,
                RequestedDate = DateTime.UtcNow,
                BorrowDate = null,
                DueDate = null,
                ReturnDate = null,
                Status = BorrowStatus.Pending
            };

            await unitOfWork.Borrows.AddAsync(record);
            await unitOfWork.SaveChangesAsync();

            logger.LogInformation("Member {MemberId} requested book {BookId}.", memberId, bookId);
            return ServiceResult.Ok("Borrow request submitted successfully. An admin will review it shortly.");
        }

        public async Task<ServiceResult> ApproveRequestAsync(int borrowRecordId, DateTime pickupDate)
        {
            var record = await unitOfWork.Borrows.GetByIdAsync(borrowRecordId);
            if (record == null)
            {
                return ServiceResult.NotFound("Borrow request not found.");
            }

            if (record.Status != BorrowStatus.Pending)
            {
                return ServiceResult.Fail("This request has already been processed.");
            }

            var book = await unitOfWork.Books.GetByIdAsync(record.BookId);
            if (book == null || book.AvailableCopies <= 0)
            {
                return ServiceResult.Fail("This book currently has no available copies.");
            }

            book.AvailableCopies--;
            unitOfWork.Books.Update(book);

            var pickupUtc = pickupDate.NormalizeLocalInputToUtc();

            record.BorrowDate = pickupUtc;
            record.DueDate = pickupUtc.AddDays(settings.LoanPeriodDays);
            record.Status = BorrowStatus.Borrowed;
            unitOfWork.Borrows.Update(record);

            await unitOfWork.SaveChangesAsync();

            logger.LogInformation("Borrow request {RecordId} approved for pickup on {PickupDate}.", borrowRecordId, pickupDate);
            return ServiceResult.Ok("Borrow request approved successfully.");
        }

        public async Task<ServiceResult> RejectRequestAsync(int borrowRecordId)
        {
            var record = await unitOfWork.Borrows.GetByIdAsync(borrowRecordId);
            if (record == null)
            {
                return ServiceResult.NotFound("Borrow request not found.");
            }

            if (record.Status != BorrowStatus.Pending)
            {
                return ServiceResult.Fail("This request has already been processed.");
            }

            record.Status = BorrowStatus.Rejected;
            unitOfWork.Borrows.Update(record);
            await unitOfWork.SaveChangesAsync();

            logger.LogInformation("Borrow request {RecordId} rejected.", borrowRecordId);
            return ServiceResult.Ok("Borrow request rejected.");
        }

        public async Task<ServiceResult> CancelRequestAsync(int borrowRecordId, string memberId)
        {
            var record = await unitOfWork.Borrows.GetByIdAsync(borrowRecordId);
            if (record == null)
            {
                return ServiceResult.NotFound("Borrow request not found.");
            }

            if (!string.Equals(record.MemberId, memberId, StringComparison.Ordinal))
            {
                return ServiceResult.Fail("You can only cancel your own borrow requests.");
            }

            if (record.Status != BorrowStatus.Pending)
            {
                return ServiceResult.Fail("Only pending requests can be cancelled.");
            }

            unitOfWork.Borrows.Remove(record);
            await unitOfWork.SaveChangesAsync();

            logger.LogInformation("Member {MemberId} cancelled pending borrow request {RecordId}.", memberId, borrowRecordId);
            return ServiceResult.Ok("Borrow request cancelled.");
        }

        public async Task<ServiceResult> CreateDirectBorrowAsync(int bookId, string memberId)
        {
            var member = await userManager.FindByIdAsync(memberId);
            if (member == null)
            {
                return ServiceResult.Fail("Selected member was not found.");
            }

            var book = await unitOfWork.Books.GetByIdAsync(bookId);
            if (book == null)
            {
                return ServiceResult.Fail("Selected book was not found.");
            }

            if (book.AvailableCopies <= 0)
            {
                return ServiceResult.Fail("This book currently has no available copies.");
            }

            if (await unitOfWork.Borrows.HasActiveOrPendingBorrowAsync(bookId, memberId))
            {
                return ServiceResult.Fail("This member already has a pending or active borrow for this book.");
            }

            book.AvailableCopies--;
            unitOfWork.Books.Update(book);

            var now = DateTime.UtcNow;
            var record = new BorrowRecord
            {
                BookId = bookId,
                MemberId = memberId,
                RequestedDate = now,
                BorrowDate = now,
                DueDate = now.AddDays(settings.LoanPeriodDays),
                Status = BorrowStatus.Borrowed
            };

            await unitOfWork.Borrows.AddAsync(record);
            await unitOfWork.SaveChangesAsync();

            logger.LogInformation("Direct borrow created for book {BookId} and member {MemberId}.", bookId, memberId);
            return ServiceResult.Ok("Book borrowed successfully.");
        }

        public async Task<ServiceResult> ReturnBookAsync(int borrowRecordId)
        {
            var record = await unitOfWork.Borrows.GetByIdAsync(borrowRecordId);
            if (record == null)
            {
                return ServiceResult.NotFound("Borrow record not found.");
            }

            if (record.Status != BorrowStatus.Borrowed)
            {
                return ServiceResult.Fail("Only actively borrowed books can be returned.");
            }

            var book = await unitOfWork.Books.GetByIdAsync(record.BookId);
            if (book != null)
            {
                book.AvailableCopies = Math.Min(book.TotalCopies, book.AvailableCopies + 1);
                unitOfWork.Books.Update(book);
            }

            var now = DateTime.UtcNow;
            record.ReturnDate = now;

            var dueDate = record.DueDate ?? record.BorrowDate?.AddDays(settings.LoanPeriodDays);
            var dueDateUtc = dueDate?.EnsureUtc();
            if (dueDateUtc.HasValue && now > dueDateUtc.Value)
            {
                int overdueDays = Math.Max(1, (int)Math.Ceiling((now - dueDateUtc.Value).TotalDays));
                decimal fineAmount = overdueDays * settings.DailyFineRate;

                record.Status = BorrowStatus.Overdue;
                unitOfWork.Borrows.Update(record);

                var fine = new Fine
                {
                    Amount = fineAmount,
                    IsPaid = false,
                    CreatedDate = now,
                    Reason = $"Overdue return ({overdueDays} day(s) late)",
                    BorrowRecordId = record.Id,
                    MemberId = record.MemberId
                };
                await unitOfWork.Fines.AddAsync(fine);
                await unitOfWork.SaveChangesAsync();

                logger.LogInformation(
                    "Borrow record {RecordId} returned {OverdueDays} day(s) late. Fine {FineAmount} created.",
                    borrowRecordId, overdueDays, fineAmount);

                return ServiceResult.OkWithWarning(
                    $"Book returned late by {overdueDays} day(s). Fine of {fineAmount:C} created.");
            }

            record.Status = BorrowStatus.Returned;
            unitOfWork.Borrows.Update(record);
            await unitOfWork.SaveChangesAsync();

            logger.LogInformation("Borrow record {RecordId} returned on time.", borrowRecordId);
            return ServiceResult.Ok("Book returned successfully.");
        }
    }
}
