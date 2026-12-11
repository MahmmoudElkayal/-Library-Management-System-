using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Options;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly UserManager<LibraryMember> userManager;
        private readonly LibrarySettings settings;

        public DashboardService(
            IUnitOfWork unitOfWork,
            UserManager<LibraryMember> userManager,
            IOptions<LibrarySettings> settings)
        {
            this.unitOfWork = unitOfWork;
            this.userManager = userManager;
            this.settings = settings.Value;
        }

        public async Task<DashboardViewModel> GetAdminDashboardAsync()
        {
            var (totalBooks, availableBooks, totalCopies) = await unitOfWork.Books.GetInventoryStatsAsync();
            var totalAuthors = await unitOfWork.Authors.CountAsync();
            var totalCategories = await unitOfWork.Categories.CountAsync();
            var totalMembers = await userManager.Users.CountAsync();
            var (activeBorrows, pendingRequests, overdueBorrows) = await unitOfWork.Borrows.GetBorrowStatsAsync(settings.LoanPeriodDays);
            var (unpaidCount, unpaidAmount) = await unitOfWork.Fines.GetUnpaidStatsAsync();
            var recentPending = await unitOfWork.Borrows.GetRecentPendingRequestsAsync(5);
            var recentOverdue = await unitOfWork.Borrows.GetRecentOverdueBorrowsAsync(settings.LoanPeriodDays, 5);

            return new DashboardViewModel
            {
                TotalBooks = totalBooks,
                AvailableBooksCount = availableBooks,
                TotalCopies = totalCopies,
                TotalAuthors = totalAuthors,
                TotalCategories = totalCategories,
                TotalMembers = totalMembers,
                ActiveBorrowsCount = activeBorrows,
                PendingRequestsCount = pendingRequests,
                OverdueBorrowsCount = overdueBorrows,
                UnpaidFinesCount = unpaidCount,
                TotalUnpaidFinesAmount = unpaidAmount,
                LoanPeriodDays = settings.LoanPeriodDays,
                RecentPendingRequests = recentPending.Select(MapBorrowListItem).ToList(),
                RecentOverdueBorrows = recentOverdue.Select(MapBorrowListItem).ToList()
            };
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
                Status = br.Status
            };
    }
}
