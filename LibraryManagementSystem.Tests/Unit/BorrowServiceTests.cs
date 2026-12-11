using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Options;
using LibraryManagementSystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LibraryManagementSystem.Tests.Unit;

public class BorrowServiceTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IBookRepository> _books = new();
    private readonly Mock<IBorrowRepository> _borrows = new();
    private readonly Mock<IFineRepository> _fines = new();
    private readonly Mock<IReservationRepository> _reservations = new();
    private readonly Mock<UserManager<LibraryMember>> _userManager;
    private readonly Mock<INotificationService> _notifications = new();
    private readonly LibrarySettings _settings = new()
    {
        LoanPeriodDays = 14,
        DailyFineRate = 2.50m,
        MaxActiveBorrowsPerMember = 5,
        BlockBorrowIfUnpaidFines = true,
        MaxRenewalsPerBorrow = 1,
        ReservationHoldHours = 48
    };

    public BorrowServiceTests()
    {
        _uow.SetupGet(x => x.Books).Returns(_books.Object);
        _uow.SetupGet(x => x.Borrows).Returns(_borrows.Object);
        _uow.SetupGet(x => x.Fines).Returns(_fines.Object);
        _uow.SetupGet(x => x.Reservations).Returns(_reservations.Object);
        _uow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _userManager = new Mock<UserManager<LibraryMember>>(
            Mock.Of<IUserStore<LibraryMember>>(),
            null!, null!, null!, null!, null!, null!, null!, null!);
    }

    private BorrowService CreateSut() => new(
        _uow.Object,
        Microsoft.Extensions.Options.Options.Create(_settings),
        _userManager.Object,
        _notifications.Object,
        NullLogger<BorrowService>.Instance);

    [Fact]
    public async Task RequestBookAsync_Succeeds_WhenEligible_CreatesPendingUtcRecord()
    {
        var book = new Book { Id = 1, Title = "Clean Code", TotalCopies = 3, AvailableCopies = 2, IsArchived = false };
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _fines.Setup(x => x.HasUnpaidFinesAsync("m1")).ReturnsAsync(false);
        _borrows.Setup(x => x.HasActiveOrPendingBorrowAsync(1, "m1")).ReturnsAsync(false);
        _borrows.Setup(x => x.GetActiveOrPendingCountForMemberAsync("m1")).ReturnsAsync(2);

        BorrowRecord? added = null;
        _borrows.Setup(x => x.AddAsync(It.IsAny<BorrowRecord>()))
            .Callback<BorrowRecord>(r => added = r)
            .Returns(Task.CompletedTask);

        var sut = CreateSut();
        var before = DateTime.UtcNow;
        var result = await sut.RequestBookAsync(1, "m1");
        var after = DateTime.UtcNow;

        Assert.True(result.Succeeded);
        Assert.NotNull(added);
        Assert.Equal(BorrowStatus.Pending, added!.Status);
        Assert.Equal(1, added.BookId);
        Assert.Equal("m1", added.MemberId);
        Assert.Equal(DateTimeKind.Utc, added.RequestedDate.Kind);
        Assert.InRange(added.RequestedDate, before, after);
        Assert.Null(added.BorrowDate);
        Assert.Null(added.DueDate);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RequestBookAsync_Fails_WhenBookMissing()
    {
        _books.Setup(x => x.GetByIdAsync(99)).ReturnsAsync((Book?)null);

        var result = await CreateSut().RequestBookAsync(99, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("not found", result.Message, StringComparison.OrdinalIgnoreCase);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RequestBookAsync_Fails_WhenOutOfStock()
    {
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 0 });

        var result = await CreateSut().RequestBookAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("no available copies", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RequestBookAsync_Fails_WhenArchived()
    {
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 2, IsArchived = true });

        var result = await CreateSut().RequestBookAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("archived", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RequestBookAsync_Fails_WhenUnpaidFinesExist()
    {
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 2 });
        _fines.Setup(x => x.HasUnpaidFinesAsync("m1")).ReturnsAsync(true);

        var result = await CreateSut().RequestBookAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("unpaid fines", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RequestBookAsync_Fails_WhenDuplicateActiveOrPendingBorrowExists()
    {
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 2 });
        _fines.Setup(x => x.HasUnpaidFinesAsync("m1")).ReturnsAsync(false);
        _borrows.Setup(x => x.HasActiveOrPendingBorrowAsync(1, "m1")).ReturnsAsync(true);

        var result = await CreateSut().RequestBookAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("already have", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RequestBookAsync_Fails_WhenAtMaxActiveBorrowsPerMember()
    {
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 2 });
        _fines.Setup(x => x.HasUnpaidFinesAsync("m1")).ReturnsAsync(false);
        _borrows.Setup(x => x.HasActiveOrPendingBorrowAsync(1, "m1")).ReturnsAsync(false);
        _borrows.Setup(x => x.GetActiveOrPendingCountForMemberAsync("m1")).ReturnsAsync(_settings.MaxActiveBorrowsPerMember);

        var result = await CreateSut().RequestBookAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("maximum limit", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ApproveRequestAsync_DecrementsCopies_SetsUtcDates_AndFulfillsReservation()
    {
        var record = new BorrowRecord { Id = 10, BookId = 1, MemberId = "m1", Status = BorrowStatus.Pending };
        var book = new Book { Id = 1, TotalCopies = 3, AvailableCopies = 2, IsArchived = false };
        var reservation = new BookReservation { Id = 5, BookId = 1, MemberId = "m1", Status = ReservationStatus.Active };

        _borrows.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(record);
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _reservations.Setup(x => x.GetActiveReservationTrackedAsync(1, "m1")).ReturnsAsync(reservation);

        var pickupLocal = new DateTime(2026, 6, 15, 10, 30, 0, DateTimeKind.Local);
        var result = await CreateSut().ApproveRequestAsync(10, pickupLocal);

        Assert.True(result.Succeeded);
        Assert.Equal(1, book.AvailableCopies);
        Assert.Equal(BorrowStatus.Borrowed, record.Status);
        Assert.NotNull(record.BorrowDate);
        Assert.NotNull(record.DueDate);
        Assert.Equal(DateTimeKind.Utc, record.BorrowDate!.Value.Kind);
        Assert.Equal(DateTimeKind.Utc, record.DueDate!.Value.Kind);
        Assert.Equal(pickupLocal.ToUniversalTime(), record.BorrowDate.Value);
        Assert.Equal(pickupLocal.ToUniversalTime().AddDays(_settings.LoanPeriodDays), record.DueDate.Value);
        Assert.Equal(ReservationStatus.Fulfilled, reservation.Status);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApproveRequestAsync_HandlesDbUpdateConcurrencyException()
    {
        var record = new BorrowRecord { Id = 10, BookId = 1, MemberId = "m1", Status = BorrowStatus.Pending };
        var book = new Book { Id = 1, TotalCopies = 3, AvailableCopies = 2, IsArchived = false };

        _borrows.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(record);
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _reservations.Setup(x => x.GetActiveReservationTrackedAsync(1, "m1")).ReturnsAsync((BookReservation?)null);
        _uow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateConcurrencyException("conflict"));

        var result = await CreateSut().ApproveRequestAsync(10, DateTime.UtcNow);

        Assert.False(result.Succeeded);
        Assert.Contains("concurrent", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReturnBookAsync_OnTime_RestoresCopiesClampedAtTotalCopies_AndSetsReturned()
    {
        var record = new BorrowRecord
        {
            Id = 10,
            BookId = 1,
            MemberId = "m1",
            Status = BorrowStatus.Borrowed,
            BorrowDate = DateTime.UtcNow.AddDays(-2),
            DueDate = DateTime.UtcNow.AddDays(5)
        };
        var book = new Book { Id = 1, TotalCopies = 2, AvailableCopies = 2, IsArchived = false };

        _borrows.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(record);
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _reservations.Setup(x => x.GetNextActiveForBookAsync(1)).ReturnsAsync((BookReservation?)null);

        var result = await CreateSut().ReturnBookAsync(10);

        Assert.True(result.Succeeded);
        Assert.False(result.IsWarning);
        Assert.Equal(2, book.AvailableCopies);
        Assert.Equal(BorrowStatus.Returned, record.Status);
        Assert.NotNull(record.ReturnDate);
        _fines.Verify(x => x.AddAsync(It.IsAny<Fine>()), Times.Never);
    }

    [Fact]
    public async Task ReturnBookAsync_BlocksDoubleReturn_WhenStatusIsNotBorrowed()
    {
        var record = new BorrowRecord { Id = 10, BookId = 1, MemberId = "m1", Status = BorrowStatus.Returned };
        _borrows.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(record);

        var result = await CreateSut().ReturnBookAsync(10);

        Assert.False(result.Succeeded);
        Assert.Contains("actively borrowed", result.Message, StringComparison.OrdinalIgnoreCase);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(12, 1)]
    [InlineData(25, 2)]
    public async Task ReturnBookAsync_Overdue_AppliesCeilingDayFineMath(int hoursOverdue, int expectedDays)
    {
        var record = new BorrowRecord
        {
            Id = 10,
            BookId = 1,
            MemberId = "m1",
            Status = BorrowStatus.Borrowed,
            BorrowDate = DateTime.UtcNow.AddDays(-20),
            DueDate = DateTime.UtcNow.AddHours(-hoursOverdue)
        };
        var book = new Book { Id = 1, TotalCopies = 3, AvailableCopies = 1, IsArchived = false };

        _borrows.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(record);
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _reservations.Setup(x => x.GetNextActiveForBookAsync(1)).ReturnsAsync((BookReservation?)null);

        Fine? createdFine = null;
        _fines.Setup(x => x.AddAsync(It.IsAny<Fine>()))
            .Callback<Fine>(f => createdFine = f)
            .Returns(Task.CompletedTask);

        var result = await CreateSut().ReturnBookAsync(10);

        Assert.True(result.Succeeded);
        Assert.True(result.IsWarning);
        Assert.Equal(BorrowStatus.Overdue, record.Status);
        Assert.Equal(2, book.AvailableCopies);
        Assert.NotNull(createdFine);
        Assert.Equal(expectedDays * _settings.DailyFineRate, createdFine!.Amount);
        Assert.False(createdFine.IsPaid);
        Assert.Equal(10, createdFine.BorrowRecordId);
        Assert.Equal("m1", createdFine.MemberId);
    }

    [Fact]
    public async Task ReturnBookAsync_PromotesNextFifoReservation_AndSucceedsEvenIfNotificationThrows()
    {
        var record = new BorrowRecord
        {
            Id = 10,
            BookId = 1,
            MemberId = "m1",
            Status = BorrowStatus.Borrowed,
            BorrowDate = DateTime.UtcNow.AddDays(-3),
            DueDate = DateTime.UtcNow.AddDays(3)
        };
        var book = new Book { Id = 1, Title = "Domain Driven Design", TotalCopies = 1, AvailableCopies = 0, IsArchived = false };
        var nextReservation = new BookReservation
        {
            Id = 77,
            BookId = 1,
            Book = book,
            MemberId = "m2",
            Member = new LibraryMember { Id = "m2", UserName = "alice", Email = "alice@test.local" },
            Status = ReservationStatus.Active
        };

        _borrows.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(record);
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _reservations.Setup(x => x.GetNextActiveForBookAsync(1)).ReturnsAsync(nextReservation);
        _notifications
            .Setup(x => x.NotifyReservationReadyAsync(
                It.IsAny<string?>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<DateTime>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SMTP down"));

        var before = DateTime.UtcNow;
        var result = await CreateSut().ReturnBookAsync(10);
        var after = DateTime.UtcNow;

        Assert.True(result.Succeeded);
        Assert.NotNull(nextReservation.ExpiresAtUtc);
        Assert.InRange(
            nextReservation.ExpiresAtUtc!.Value,
            before.AddHours(_settings.ReservationHoldHours).AddSeconds(-2),
            after.AddHours(_settings.ReservationHoldHours).AddSeconds(2));
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task CancelRequestAsync_AllowsOwnerOnPending()
    {
        var record = new BorrowRecord { Id = 15, MemberId = "m1", Status = BorrowStatus.Pending };
        _borrows.Setup(x => x.GetByIdAsync(15)).ReturnsAsync(record);

        var result = await CreateSut().CancelRequestAsync(15, "m1");

        Assert.True(result.Succeeded);
        _borrows.Verify(x => x.Remove(record), Times.Once);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CancelRequestAsync_RejectsNonOwner()
    {
        var record = new BorrowRecord { Id = 15, MemberId = "m1", Status = BorrowStatus.Pending };
        _borrows.Setup(x => x.GetByIdAsync(15)).ReturnsAsync(record);

        var result = await CreateSut().CancelRequestAsync(15, "other-member");

        Assert.False(result.Succeeded);
        _borrows.Verify(x => x.Remove(It.IsAny<BorrowRecord>()), Times.Never);
    }

    [Fact]
    public async Task CancelRequestAsync_RejectsNonPending()
    {
        var record = new BorrowRecord { Id = 15, MemberId = "m1", Status = BorrowStatus.Borrowed };
        _borrows.Setup(x => x.GetByIdAsync(15)).ReturnsAsync(record);

        var result = await CreateSut().CancelRequestAsync(15, "m1");

        Assert.False(result.Succeeded);
        _borrows.Verify(x => x.Remove(It.IsAny<BorrowRecord>()), Times.Never);
    }

    [Fact]
    public async Task CreateDirectBorrowAsync_RejectsMissingMember()
    {
        _userManager.Setup(x => x.FindByIdAsync("missing")).ReturnsAsync((LibraryMember?)null);

        var result = await CreateSut().CreateDirectBorrowAsync(1, "missing");

        Assert.False(result.Succeeded);
        Assert.Contains("member", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateDirectBorrowAsync_RejectsArchivedBook()
    {
        _userManager.Setup(x => x.FindByIdAsync("m1")).ReturnsAsync(new LibraryMember { Id = "m1" });
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 2, IsArchived = true });

        var result = await CreateSut().CreateDirectBorrowAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("archived", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateDirectBorrowAsync_DecrementsStockAndSetsBorrowed()
    {
        var member = new LibraryMember { Id = "m1", UserName = "john" };
        var book = new Book { Id = 1, TotalCopies = 3, AvailableCopies = 2, IsArchived = false };

        _userManager.Setup(x => x.FindByIdAsync("m1")).ReturnsAsync(member);
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _borrows.Setup(x => x.HasActiveOrPendingBorrowAsync(1, "m1")).ReturnsAsync(false);
        _reservations.Setup(x => x.GetActiveReservationTrackedAsync(1, "m1")).ReturnsAsync((BookReservation?)null);

        BorrowRecord? added = null;
        _borrows.Setup(x => x.AddAsync(It.IsAny<BorrowRecord>()))
            .Callback<BorrowRecord>(r => added = r)
            .Returns(Task.CompletedTask);

        var result = await CreateSut().CreateDirectBorrowAsync(1, "m1");

        Assert.True(result.Succeeded);
        Assert.Equal(1, book.AvailableCopies);
        Assert.NotNull(added);
        Assert.Equal(BorrowStatus.Borrowed, added!.Status);
        Assert.NotNull(added.BorrowDate);
        Assert.NotNull(added.DueDate);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RenewBorrowAsync_ExtendsDueDate_IncrementsRenewalCount_AndClearsDueSoonFlag()
    {
        var originalDue = DateTime.UtcNow.AddDays(3);
        var record = new BorrowRecord
        {
            Id = 20,
            BookId = 1,
            MemberId = "m1",
            Status = BorrowStatus.Borrowed,
            DueDate = originalDue,
            RenewalCount = 0,
            DueSoonNotificationSent = true
        };

        _borrows.Setup(x => x.GetByIdAsync(20)).ReturnsAsync(record);
        _fines.Setup(x => x.HasUnpaidFinesAsync("m1")).ReturnsAsync(false);
        _reservations.Setup(x => x.HasActiveReservationForBookAsync(1)).ReturnsAsync(false);

        var result = await CreateSut().RenewBorrowAsync(20, "m1");

        Assert.True(result.Succeeded);
        Assert.Equal(originalDue.AddDays(_settings.LoanPeriodDays), record.DueDate);
        Assert.Equal(1, record.RenewalCount);
        Assert.False(record.DueSoonNotificationSent);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RenewBorrowAsync_RejectsNonOwner()
    {
        var record = new BorrowRecord
        {
            Id = 20,
            BookId = 1,
            MemberId = "m1",
            Status = BorrowStatus.Borrowed,
            DueDate = DateTime.UtcNow.AddDays(3)
        };
        _borrows.Setup(x => x.GetByIdAsync(20)).ReturnsAsync(record);

        var result = await CreateSut().RenewBorrowAsync(20, "m2");

        Assert.False(result.Succeeded);
        Assert.Contains("own borrows", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RenewBorrowAsync_RejectsOverdueLoan()
    {
        var record = new BorrowRecord
        {
            Id = 20,
            BookId = 1,
            MemberId = "m1",
            Status = BorrowStatus.Borrowed,
            DueDate = DateTime.UtcNow.AddHours(-1)
        };
        _borrows.Setup(x => x.GetByIdAsync(20)).ReturnsAsync(record);

        var result = await CreateSut().RenewBorrowAsync(20, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("Overdue", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RenewBorrowAsync_RejectsMaxRenewalsReached()
    {
        var record = new BorrowRecord
        {
            Id = 20,
            BookId = 1,
            MemberId = "m1",
            Status = BorrowStatus.Borrowed,
            DueDate = DateTime.UtcNow.AddDays(3),
            RenewalCount = _settings.MaxRenewalsPerBorrow
        };
        _borrows.Setup(x => x.GetByIdAsync(20)).ReturnsAsync(record);

        var result = await CreateSut().RenewBorrowAsync(20, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("maximum", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RenewBorrowAsync_RejectsUnpaidFines()
    {
        var record = new BorrowRecord
        {
            Id = 20,
            BookId = 1,
            MemberId = "m1",
            Status = BorrowStatus.Borrowed,
            DueDate = DateTime.UtcNow.AddDays(3),
            RenewalCount = 0
        };
        _borrows.Setup(x => x.GetByIdAsync(20)).ReturnsAsync(record);
        _fines.Setup(x => x.HasUnpaidFinesAsync("m1")).ReturnsAsync(true);

        var result = await CreateSut().RenewBorrowAsync(20, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("unpaid fines", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RenewBorrowAsync_RejectsBookWithActiveReservations()
    {
        var record = new BorrowRecord
        {
            Id = 20,
            BookId = 1,
            MemberId = "m1",
            Status = BorrowStatus.Borrowed,
            DueDate = DateTime.UtcNow.AddDays(3),
            RenewalCount = 0
        };
        _borrows.Setup(x => x.GetByIdAsync(20)).ReturnsAsync(record);
        _fines.Setup(x => x.HasUnpaidFinesAsync("m1")).ReturnsAsync(false);
        _reservations.Setup(x => x.HasActiveReservationForBookAsync(1)).ReturnsAsync(true);

        var result = await CreateSut().RenewBorrowAsync(20, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("reserved", result.Message, StringComparison.OrdinalIgnoreCase);
    }
}
