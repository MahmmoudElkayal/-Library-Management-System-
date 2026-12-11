using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace LibraryManagementSystem.Tests.Unit;

public class DomainServicesTests
{
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IBookRepository> _books = new();
    private readonly Mock<IBorrowRepository> _borrows = new();
    private readonly Mock<IFineRepository> _fines = new();
    private readonly Mock<IReservationRepository> _reservations = new();
    private readonly Mock<IFileStorageService> _fileStorage = new();
    private readonly Mock<UserManager<LibraryMember>> _userManager;

    public DomainServicesTests()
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

    // --- BookService ---

    [Fact]
    public async Task BookService_UpdateBookAsync_RejectsTotalCopiesBelowCheckedOutCopies()
    {
        var book = new Book
        {
            Id = 1,
            Title = "Test Book",
            TotalCopies = 5,
            AvailableCopies = 2, // 3 checked out
            RowVersion = Array.Empty<byte>()
        };
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);

        var sut = new BookService(_uow.Object, _fileStorage.Object, NullLogger<BookService>.Instance);
        var vm = new BookEditViewModel
        {
            Id = 1,
            Title = "Test Book",
            TotalCopies = 2, // < 3 checked out
            AuthorId = 1,
            CategoryId = 1
        };

        var result = await sut.UpdateBookAsync(vm);

        Assert.False(result.Succeeded);
        Assert.Equal(nameof(BookEditViewModel.TotalCopies), result.FieldName);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task BookService_UpdateBookAsync_RejectsMissingRowVersionBase64_WhenBookHasRowVersion()
    {
        var book = new Book
        {
            Id = 1,
            Title = "Test Book",
            TotalCopies = 2,
            AvailableCopies = 2,
            RowVersion = new byte[] { 1, 2, 3, 4 }
        };
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);

        var sut = new BookService(_uow.Object, _fileStorage.Object, NullLogger<BookService>.Instance);
        var vm = new BookEditViewModel
        {
            Id = 1,
            Title = "Test Book",
            TotalCopies = 2,
            AuthorId = 1,
            CategoryId = 1,
            RowVersionBase64 = null
        };

        var result = await sut.UpdateBookAsync(vm);

        Assert.False(result.Succeeded);
        Assert.Contains("concurrency token is missing", result.Message, StringComparison.OrdinalIgnoreCase);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task BookService_UpdateBookAsync_OnConcurrencyException_DeletesNewCoverAndRestoresOldCover()
    {
        var rowVersion = new byte[] { 1, 2, 3, 4 };
        var book = new Book
        {
            Id = 1,
            Title = "Old Title",
            TotalCopies = 2,
            AvailableCopies = 2,
            CoverImage = "old-cover.png",
            RowVersion = rowVersion
        };
        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _fileStorage.Setup(x => x.SaveImageAsync(It.IsAny<IFormFile>(), "books", It.IsAny<CancellationToken>()))
            .ReturnsAsync("new-cover.png");
        _uow.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateConcurrencyException("conflict"));

        var uploadMock = new Mock<IFormFile>();
        uploadMock.SetupGet(f => f.Length).Returns(100);

        var sut = new BookService(_uow.Object, _fileStorage.Object, NullLogger<BookService>.Instance);
        var vm = new BookEditViewModel
        {
            Id = 1,
            Title = "New Title",
            TotalCopies = 2,
            AuthorId = 1,
            CategoryId = 1,
            CoverImage = uploadMock.Object,
            RowVersionBase64 = Convert.ToBase64String(rowVersion)
        };

        var result = await sut.UpdateBookAsync(vm);

        Assert.False(result.Succeeded);
        Assert.Equal("old-cover.png", book.CoverImage);
        _fileStorage.Verify(x => x.DeleteImage("new-cover.png", "books"), Times.Once);
        _fileStorage.Verify(x => x.DeleteImage("old-cover.png", "books"), Times.Never);
    }

    [Fact]
    public async Task BookService_ArchiveBookAsync_ArchivesBookAndCancelsActiveReservationsAtomically()
    {
        var book = new Book { Id = 1, Title = "Legacy Book", IsArchived = false };
        var res1 = new BookReservation { Id = 10, BookId = 1, Status = ReservationStatus.Active };
        var res2 = new BookReservation { Id = 11, BookId = 1, Status = ReservationStatus.Active };

        _books.Setup(x => x.GetByIdAsync(1)).ReturnsAsync(book);
        _reservations.Setup(x => x.GetActiveByBookIdTrackedAsync(1)).ReturnsAsync(new List<BookReservation> { res1, res2 });

        var sut = new BookService(_uow.Object, _fileStorage.Object, NullLogger<BookService>.Instance);
        var result = await sut.ArchiveBookAsync(1);

        Assert.True(result.Succeeded);
        Assert.True(book.IsArchived);
        Assert.Equal(ReservationStatus.Cancelled, res1.Status);
        Assert.Equal(ReservationStatus.Cancelled, res2.Status);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // --- FineService ---

    [Fact]
    public async Task FineService_CreateFineAsync_RejectsBorrowRecordOwnedByAnotherMember()
    {
        _borrows.Setup(x => x.GetByIdAsync(5)).ReturnsAsync(new BorrowRecord { Id = 5, MemberId = "member-A" });

        var sut = new FineService(_uow.Object, _userManager.Object, NullLogger<FineService>.Instance);
        var vm = new FineAddViewModel
        {
            MemberId = "member-B",
            BorrowRecordId = 5,
            Amount = 10.00m,
            Reason = "Damaged cover"
        };

        var result = await sut.CreateFineAsync(vm);

        Assert.False(result.Succeeded);
        Assert.Equal(nameof(FineAddViewModel.BorrowRecordId), result.FieldName);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FineService_CreateFineAsync_SucceedsWithUtcCreatedDate_ForMatchingMember()
    {
        _borrows.Setup(x => x.GetByIdAsync(5)).ReturnsAsync(new BorrowRecord { Id = 5, MemberId = "member-A" });

        Fine? added = null;
        _fines.Setup(x => x.AddAsync(It.IsAny<Fine>()))
            .Callback<Fine>(f => added = f)
            .Returns(Task.CompletedTask);

        var sut = new FineService(_uow.Object, _userManager.Object, NullLogger<FineService>.Instance);
        var vm = new FineAddViewModel
        {
            MemberId = "member-A",
            BorrowRecordId = 5,
            Amount = 15.50m,
            Reason = "  Lost pages  "
        };

        var before = DateTime.UtcNow;
        var result = await sut.CreateFineAsync(vm);
        var after = DateTime.UtcNow;

        Assert.True(result.Succeeded);
        Assert.NotNull(added);
        Assert.Equal(15.50m, added!.Amount);
        Assert.Equal("Lost pages", added.Reason);
        Assert.False(added.IsPaid);
        Assert.Equal(DateTimeKind.Utc, added.CreatedDate.Kind);
        Assert.InRange(added.CreatedDate, before, after);
        _uow.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // --- MemberService ---

    [Fact]
    public async Task MemberService_ToggleLockoutAsync_RejectsSelfLock()
    {
        var sut = new MemberService(_userManager.Object, _uow.Object, NullLogger<MemberService>.Instance);

        var result = await sut.ToggleLockoutAsync("admin-1", "admin-1");

        Assert.False(result.Succeeded);
        Assert.Contains("own account", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MemberService_ToggleLockoutAsync_RejectsLockingLastAdmin()
    {
        var targetAdmin = new LibraryMember { Id = "admin-2", UserName = "admin2", LockoutEnd = null };
        _userManager.Setup(x => x.FindByIdAsync("admin-2")).ReturnsAsync(targetAdmin);
        _userManager.Setup(x => x.IsInRoleAsync(targetAdmin, "Admin")).ReturnsAsync(true);
        _userManager.Setup(x => x.GetUsersInRoleAsync("Admin")).ReturnsAsync(new List<LibraryMember> { targetAdmin });

        var sut = new MemberService(_userManager.Object, _uow.Object, NullLogger<MemberService>.Instance);
        var result = await sut.ToggleLockoutAsync("admin-2", "admin-1");

        Assert.False(result.Succeeded);
        Assert.Contains("last remaining administrator", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MemberService_ToggleAdminRoleAsync_RejectsSelfDemotion()
    {
        var sut = new MemberService(_userManager.Object, _uow.Object, NullLogger<MemberService>.Instance);

        var result = await sut.ToggleAdminRoleAsync("admin-1", "admin-1");

        Assert.False(result.Succeeded);
        Assert.Contains("own administrator role", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task MemberService_ToggleAdminRoleAsync_RejectsDemotingLastAdmin()
    {
        var targetAdmin = new LibraryMember { Id = "admin-2", UserName = "admin2" };
        _userManager.Setup(x => x.FindByIdAsync("admin-2")).ReturnsAsync(targetAdmin);
        _userManager.Setup(x => x.IsInRoleAsync(targetAdmin, "Admin")).ReturnsAsync(true);
        _userManager.Setup(x => x.GetUsersInRoleAsync("Admin")).ReturnsAsync(new List<LibraryMember> { targetAdmin });

        var sut = new MemberService(_userManager.Object, _uow.Object, NullLogger<MemberService>.Instance);
        var result = await sut.ToggleAdminRoleAsync("admin-2", "admin-1");

        Assert.False(result.Succeeded);
        Assert.Contains("last remaining administrator", result.Message, StringComparison.OrdinalIgnoreCase);
    }
}
