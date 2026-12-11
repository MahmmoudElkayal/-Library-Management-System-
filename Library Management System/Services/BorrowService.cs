using LibraryManagementSystem.Helpers;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Options;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Services
{
    public class BorrowService : IBorrowService
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly LibrarySettings settings;
        private readonly UserManager<LibraryMember> userManager;
        private readonly INotificationService notificationService;
        private readonly ILogger<BorrowService> logger;

        public BorrowService(
            IUnitOfWork unitOfWork,
            IOptions<LibrarySettings> settings,
            UserManager<LibraryMember> userManager,
            INotificationService notificationService,
            ILogger<BorrowService> logger)
        {
            this.unitOfWork = unitOfWork;
            this.settings = settings.Value;
            this.userManager = userManager;
            this.notificationService = notificationService;
            this.logger = logger;
        }

        public async Task<BorrowFilterViewModel> GetBorrowsPageAsync(
            string? search,
            BorrowStatus? status,
            bool overdueOnly,
            int page,
            int pageSize)
        {
            var pagedRecords = await unitOfWork.Borrows.SearchPagedAsync(
                search,
                status,
                overdueOnly,
                settings.LoanPeriodDays,
                page,
                pageSize);

            return new BorrowFilterViewModel
            {
                Search = search,
                Status = status,
                OverdueOnly = overdueOnly,
                LoanPeriodDays = settings.LoanPeriodDays,
                DailyFineRate = settings.DailyFineRate,
                Records = new PagedResult<BorrowListItemViewModel>
                {
                    Page = pagedRecords.Page,
                    PageSize = pagedRecords.PageSize,
                    TotalCount = pagedRecords.TotalCount,
                    Items = pagedRecords.Items.Select(MapBorrowListItem).ToList()
                }
            };
        }

        public async Task<PendingRequestsViewModel> GetPendingRequestsAsync()
        {
            var pending = await unitOfWork.Borrows.GetPendingRequestsAsync();
            return new PendingRequestsViewModel
            {
                Requests = pending.Select(MapBorrowListItem).ToList()
            };
        }

        public async Task<MyBorrowsViewModel> GetMemberBorrowsAsync(string memberId)
        {
            var records = await unitOfWork.Borrows.GetByMemberIdAsync(memberId);
            bool hasUnpaidFines = settings.BlockBorrowIfUnpaidFines &&
                await unitOfWork.Fines.HasUnpaidFinesAsync(memberId);
            var activeBookIds = records
                .Where(r => r.Status == BorrowStatus.Borrowed)
                .Select(r => r.BookId)
                .Distinct()
                .ToList();
            var activeReservations = await unitOfWork.Reservations.GetActiveCountsByBookIdsAsync(activeBookIds);

            var items = records.Select(br =>
            {
                var item = MapBorrowListItem(br);
                var dueUtc = (br.DueDate ?? br.BorrowDate?.AddDays(settings.LoanPeriodDays))?.EnsureUtc();
                item.CanRenew = br.Status == BorrowStatus.Borrowed
                    && br.RenewalCount < settings.MaxRenewalsPerBorrow
                    && dueUtc.HasValue
                    && dueUtc.Value >= DateTime.UtcNow
                    && !hasUnpaidFines
                    && !activeReservations.ContainsKey(br.BookId);
                return item;
            }).ToList();

            return new MyBorrowsViewModel
            {
                LoanPeriodDays = settings.LoanPeriodDays,
                Records = items
            };
        }

        public async Task<BorrowRequestViewModel> GetRequestBookFormAsync(int? bookId = null)
        {
            var vm = new BorrowRequestViewModel
            {
                BookId = bookId ?? 0
            };
            await PopulateRequestBookFormAsync(vm);
            return vm;
        }

        public async Task PopulateRequestBookFormAsync(BorrowRequestViewModel vm)
        {
            var books = await unitOfWork.Books.GetAvailableBooksAsync();
            vm.Books = books
                .Select(b => new LookupItemViewModel { Id = b.Id, Name = b.Title })
                .ToList();
        }

        public async Task<ServiceResult<BorrowApproveViewModel>> GetApproveFormAsync(int id)
        {
            var record = await unitOfWork.Borrows.GetByIdWithDetailsAsync(id);
            if (record == null)
            {
                return ServiceResult<BorrowApproveViewModel>.NotFound("Borrow request not found.");
            }

            if (record.Status != BorrowStatus.Pending)
            {
                return ServiceResult<BorrowApproveViewModel>.Fail("This request has already been processed.");
            }

            var localNow = DateTime.Now;
            var vm = new BorrowApproveViewModel
            {
                Id = record.Id,
                PickupDate = new DateTime(
                    localNow.Year,
                    localNow.Month,
                    localNow.Day,
                    localNow.Hour,
                    localNow.Minute,
                    0,
                    DateTimeKind.Local),
                BookTitle = record.Book?.Title,
                MemberName = record.Member?.UserName,
                RequestedDateDisplay = record.RequestedDate.ToLocalDateTimeString()
            };

            return ServiceResult<BorrowApproveViewModel>.Ok(vm);
        }

        public async Task PopulateApproveFormDetailsAsync(BorrowApproveViewModel vm)
        {
            var record = await unitOfWork.Borrows.GetByIdWithDetailsAsync(vm.Id);
            if (record == null)
            {
                return;
            }

            vm.BookTitle = record.Book?.Title;
            vm.MemberName = record.Member?.UserName;
            vm.RequestedDateDisplay = record.RequestedDate.ToLocalDateTimeString();
        }

        public async Task<BorrowAddViewModel> GetDirectBorrowFormAsync()
        {
            var vm = new BorrowAddViewModel();
            await PopulateDirectBorrowFormAsync(vm);
            return vm;
        }

        public async Task PopulateDirectBorrowFormAsync(BorrowAddViewModel vm)
        {
            var books = await unitOfWork.Books.GetAvailableBooksAsync();
            vm.Books = books
                .Select(b => new LookupItemViewModel { Id = b.Id, Name = b.Title })
                .ToList();

            vm.Members = await userManager.Users
                .AsNoTracking()
                .OrderBy(u => u.UserName)
                .Select(u => new StringLookupItemViewModel
                {
                    Id = u.Id,
                    Name = u.UserName ?? u.Email ?? u.Id
                })
                .ToListAsync();
        }

        public async Task<ServiceResult> RequestBookAsync(int bookId, string memberId)
        {
            var book = await unitOfWork.Books.GetByIdAsync(bookId);
            if (book == null)
            {
                return ServiceResult.Fail("Selected book was not found.");
            }

            if (book.IsArchived)
            {
                return ServiceResult.Fail("This book is archived and cannot be borrowed.");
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

            if (book.IsArchived)
            {
                return ServiceResult.Fail("This book is archived and cannot be borrowed.");
            }

            var activeReservation = await unitOfWork.Reservations.GetActiveReservationTrackedAsync(
                record.BookId,
                record.MemberId);

            try
            {
                book.AvailableCopies--;
                unitOfWork.Books.Update(book);

                var pickupUtc = pickupDate.NormalizeLocalInputToUtc();

                record.BorrowDate = pickupUtc;
                record.DueDate = pickupUtc.AddDays(settings.LoanPeriodDays);
                record.Status = BorrowStatus.Borrowed;
                unitOfWork.Borrows.Update(record);

                if (activeReservation != null)
                {
                    activeReservation.Status = ReservationStatus.Fulfilled;
                }

                await unitOfWork.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(ex, "Concurrency conflict while approving borrow request {RecordId}.", borrowRecordId);
                return ServiceResult.Fail(
                    "A concurrent update occurred on this book or borrow record. Please try again.");
            }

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

            if (book.IsArchived)
            {
                return ServiceResult.Fail("This book is archived and cannot be borrowed.");
            }

            if (book.AvailableCopies <= 0)
            {
                return ServiceResult.Fail("This book currently has no available copies.");
            }

            if (await unitOfWork.Borrows.HasActiveOrPendingBorrowAsync(bookId, memberId))
            {
                return ServiceResult.Fail("This member already has a pending or active borrow for this book.");
            }

            var activeReservation = await unitOfWork.Reservations.GetActiveReservationTrackedAsync(bookId, memberId);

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

            if (activeReservation != null)
            {
                activeReservation.Status = ReservationStatus.Fulfilled;
            }

            try
            {
                await unitOfWork.Borrows.AddAsync(record);
                await unitOfWork.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(ex, "Concurrency conflict while creating a direct borrow for book {BookId}.", bookId);
                return ServiceResult.Fail(
                    "A concurrent update occurred on this book or borrow record. Please try again.");
            }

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

            var now = DateTime.UtcNow;
            var dueDate = record.DueDate ?? record.BorrowDate?.AddDays(settings.LoanPeriodDays);
            var dueDateUtc = dueDate?.EnsureUtc();
            bool isLate = dueDateUtc.HasValue && now > dueDateUtc.Value;
            int overdueDays = 0;
            decimal fineAmount = 0m;

            Book? book = null;
            try
            {
                book = await unitOfWork.Books.GetByIdAsync(record.BookId);
                if (book != null)
                {
                    book.AvailableCopies = Math.Min(book.TotalCopies, book.AvailableCopies + 1);
                    unitOfWork.Books.Update(book);
                }

                record.ReturnDate = now;

                if (isLate && dueDateUtc.HasValue)
                {
                    overdueDays = Math.Max(1, (int)Math.Ceiling((now - dueDateUtc.Value).TotalDays));
                    fineAmount = overdueDays * settings.DailyFineRate;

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
                }
                else
                {
                    record.Status = BorrowStatus.Returned;
                    unitOfWork.Borrows.Update(record);
                }

                await unitOfWork.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(ex, "Concurrency conflict while returning borrow record {RecordId}.", borrowRecordId);
                return ServiceResult.Fail(
                    "A concurrent update occurred on this book or borrow record. Please try again.");
            }

            if (book == null || !book.IsArchived)
            {
                await PromoteNextReservationAsync(record.BookId);
            }

            if (isLate)
            {
                logger.LogInformation(
                    "Borrow record {RecordId} returned {OverdueDays} day(s) late. Fine {FineAmount} created.",
                    borrowRecordId, overdueDays, fineAmount);

                return ServiceResult.OkWithWarning(
                    $"Book returned late by {overdueDays} day(s). Fine of {fineAmount:C} created.");
            }

            logger.LogInformation("Borrow record {RecordId} returned on time.", borrowRecordId);
            return ServiceResult.Ok("Book returned successfully.");
        }

        public async Task<ServiceResult> RenewBorrowAsync(int borrowRecordId, string memberId)
        {
            var record = await unitOfWork.Borrows.GetByIdAsync(borrowRecordId);
            if (record == null)
            {
                return ServiceResult.NotFound("Borrow record not found.");
            }

            if (!string.Equals(record.MemberId, memberId, StringComparison.Ordinal))
            {
                return ServiceResult.Fail("You can only renew your own borrows.");
            }

            if (record.Status != BorrowStatus.Borrowed)
            {
                return ServiceResult.Fail("Only actively borrowed books can be renewed.");
            }

            var dueDate = record.DueDate ?? record.BorrowDate?.AddDays(settings.LoanPeriodDays);
            var dueDateUtc = dueDate?.EnsureUtc();
            if (!dueDateUtc.HasValue || DateTime.UtcNow > dueDateUtc.Value)
            {
                return ServiceResult.Fail(
                    "Overdue items cannot be renewed. Please return the book and settle any fines.");
            }

            if (record.RenewalCount >= settings.MaxRenewalsPerBorrow)
            {
                return ServiceResult.Fail(
                    $"This loan has reached the maximum of {settings.MaxRenewalsPerBorrow} renewal(s).");
            }

            if (settings.BlockBorrowIfUnpaidFines && await unitOfWork.Fines.HasUnpaidFinesAsync(memberId))
            {
                return ServiceResult.Fail(
                    "You have unpaid fines. Please settle your fines before renewing books.");
            }

            if (await unitOfWork.Reservations.HasActiveReservationForBookAsync(record.BookId))
            {
                return ServiceResult.Fail("This book is reserved by another member and cannot be renewed.");
            }

            record.DueDate = dueDateUtc.Value.AddDays(settings.LoanPeriodDays);
            record.RenewalCount++;
            record.DueSoonNotificationSent = false;
            unitOfWork.Borrows.Update(record);

            try
            {
                await unitOfWork.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(ex, "Concurrency conflict while renewing borrow record {RecordId}.", borrowRecordId);
                return ServiceResult.Fail(
                    "A concurrent update occurred on this book or borrow record. Please try again.");
            }

            logger.LogInformation(
                "Borrow record {RecordId} renewed. New due date {DueDate}.",
                borrowRecordId, record.DueDate);
            return ServiceResult.Ok("Borrow renewed successfully.");
        }

        private async Task PromoteNextReservationAsync(int bookId)
        {
            BookReservation? nextReservation;
            try
            {
                nextReservation = await unitOfWork.Reservations.GetNextActiveForBookAsync(bookId);
                if (nextReservation == null || nextReservation.Book?.IsArchived == true)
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
                    "Concurrency conflict while promoting a reservation for book {BookId}.",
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

        private static BorrowListItemViewModel MapBorrowListItem(BorrowRecord br) =>
            new()
            {
                Id = br.Id,
                BookId = br.BookId,
                BookTitle = br.Book?.Title ?? string.Empty,
                MemberId = br.MemberId,
                MemberName = br.Member?.UserName ?? string.Empty,
                RequestedDate = br.RequestedDate,
                BorrowDate = br.BorrowDate,
                DueDate = br.DueDate,
                ReturnDate = br.ReturnDate,
                Status = br.Status,
                RenewalCount = br.RenewalCount
            };
    }
}
