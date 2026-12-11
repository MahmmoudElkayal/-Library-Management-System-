using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Options;
using LibraryManagementSystem.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LibraryManagementSystem.Tests.Unit;

public class ReservationServiceTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IBookRepository> _books = new();
    private readonly Mock<IBorrowRepository> _borrows = new();
    private readonly Mock<IFineRepository> _fines = new();
    private readonly Mock<IReservationRepository> _reservations = new();
    private readonly Mock<INotificationService> _notifications = new();
    private readonly LibrarySettings _settings = new()
    {
        BlockBorrowIfUnpaidFines = true,
        ReservationHoldHours = 48
    };

    public ReservationServiceTests()
    {
        _uow.SetupGet(x => x.Books).Returns(_books.Object);
        _uow.SetupGet(x => x.Borrows).Returns(_borrows.Object);
        _uow.SetupGet(x => x.Fines).Returns(_fines.Object);
        _uow.SetupGet(x => x.Reservations).Returns(_reservations.Object);
        _uow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    private ReservationService CreateSut() => new(
        _uow.Object,
        Microsoft.Extensions.Options.Options.Create(_settings),
        _notifications.Object,
        NullLogger<ReservationService>.Instance);

    [Fact]
    public async Task ReserveBookAsync_Succeeds_WhenAvailableCopiesIsZero()
    {
        var book = new Book { Id = 1, Title = "Refactoring", TotalCopies = 2, AvailableCopies = 0, IsArchived = false };
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _borrows.Setup(x => x.HasActiveOrPendingBorrowAsync(1, "m1")).ReturnsAsync(false);
        _reservations.Setup(x => x.HasActiveReservationAsync(1, "m1")).ReturnsAsync(false);
        _fines.Setup(x => x.HasUnpaidFinesAsync("m1")).ReturnsAsync(false);

        BookReservation? added = null;
        _reservations.Setup(x => x.AddAsync(It.IsAny<BookReservation>()))
            .Callback<BookReservation>(r => added = r)
            .Returns(Task.CompletedTask);

        var result = await CreateSut().ReserveBookAsync(1, "m1");

        Assert.True(result.Succeeded);
        Assert.NotNull(added);
        Assert.Equal(ReservationStatus.Active, added!.Status);
        Assert.Equal(1, added.BookId);
        Assert.Equal("m1", added.MemberId);
        Assert.Equal(DateTimeKind.Utc, added.ReservedAtUtc.Kind);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReserveBookAsync_Rejects_WhenAvailableCopiesGreaterThanZero()
    {
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 1 });

        var result = await CreateSut().ReserveBookAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("available", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReserveBookAsync_Rejects_WhenBookArchived()
    {
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 0, IsArchived = true });

        var result = await CreateSut().ReserveBookAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("archived", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReserveBookAsync_Rejects_WhenDuplicateReservationExists()
    {
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 0 });
        _borrows.Setup(x => x.HasActiveOrPendingBorrowAsync(1, "m1")).ReturnsAsync(false);
        _reservations.Setup(x => x.HasActiveReservationAsync(1, "m1")).ReturnsAsync(true);

        var result = await CreateSut().ReserveBookAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("already have an active reservation", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReserveBookAsync_Rejects_WhenUnpaidFinesExist()
    {
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(new Book { Id = 1, TotalCopies = 2, AvailableCopies = 0 });
        _borrows.Setup(x => x.HasActiveOrPendingBorrowAsync(1, "m1")).ReturnsAsync(false);
        _reservations.Setup(x => x.HasActiveReservationAsync(1, "m1")).ReturnsAsync(false);
        _fines.Setup(x => x.HasUnpaidFinesAsync("m1")).ReturnsAsync(true);

        var result = await CreateSut().ReserveBookAsync(1, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("unpaid fines", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CancelReservationAsync_EnforcesOwnership()
    {
        var reservation = new BookReservation { Id = 10, BookId = 1, MemberId = "owner", Status = ReservationStatus.Active };
        _reservations.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(reservation);

        var result = await CreateSut().CancelReservationAsync(10, "intruder");

        Assert.False(result.Succeeded);
        Assert.Equal(ReservationStatus.Active, reservation.Status);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CancelReservationAsync_PromotesNextFifoReservation_WhenHeldReservationCancelledOnAvailableBook()
    {
        var book = new Book { Id = 1, Title = "Pragmatic Programmer", TotalCopies = 1, AvailableCopies = 1, IsArchived = false };
        var heldReservation = new BookReservation
        {
            Id = 10,
            BookId = 1,
            MemberId = "m1",
            Status = ReservationStatus.Active,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(12)
        };
        var nextReservation = new BookReservation
        {
            Id = 11,
            BookId = 1,
            Book = book,
            MemberId = "m2",
            Member = new LibraryMember { Id = "m2", UserName = "bob", Email = "bob@test.local" },
            Status = ReservationStatus.Active,
            ExpiresAtUtc = null
        };

        _reservations.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(heldReservation);
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _reservations.Setup(x => x.GetNextActiveForBookAsync(1)).ReturnsAsync(nextReservation);

        var result = await CreateSut().CancelReservationAsync(10, "m1");

        Assert.True(result.Succeeded);
        Assert.Equal(ReservationStatus.Cancelled, heldReservation.Status);
        Assert.NotNull(nextReservation.ExpiresAtUtc);
        _notifications.Verify(
            x => x.NotifyReservationReadyAsync("bob@test.local", "bob", "Pragmatic Programmer", nextReservation.ExpiresAtUtc!.Value, It.IsAny<CancellationToken>()),
            Times.Once);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task CancelReservationAsync_HandlesDbUpdateConcurrencyException()
    {
        var reservation = new BookReservation { Id = 10, BookId = 1, MemberId = "m1", Status = ReservationStatus.Active };
        _reservations.Setup(x => x.GetByIdAsync(10)).ReturnsAsync(reservation);
        _uow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateConcurrencyException("conflict"));

        var result = await CreateSut().CancelReservationAsync(10, "m1");

        Assert.False(result.Succeeded);
        Assert.Contains("concurrent", result.Message, StringComparison.OrdinalIgnoreCase);
    }
}
