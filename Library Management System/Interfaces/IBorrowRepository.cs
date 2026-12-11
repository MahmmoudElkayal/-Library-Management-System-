using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IBorrowRepository : IRepository<BorrowRecord>
    {
        Task<List<BorrowRecord>> GetAllWithDetailsAsync();
        Task<BorrowRecord?> GetByIdWithDetailsAsync(int id);
        Task<List<BorrowRecord>> GetByMemberIdAsync(string memberId);
        Task<List<BorrowRecord>> GetPendingRequestsAsync();
        Task<bool> HasActiveOrPendingBorrowAsync(int bookId, string memberId);
        Task<bool> HasRecordsForBookAsync(int bookId);
        Task<PagedResult<BorrowRecord>> SearchPagedAsync(string? search, BorrowStatus? status, bool overdueOnly, int loanPeriodDays, int page, int pageSize);
        Task<int> GetActiveOrPendingCountForMemberAsync(string memberId);
        Task<(int Active, int Pending, int Overdue)> GetBorrowStatsAsync(int loanPeriodDays);
        Task<List<BorrowRecord>> GetRecentOverdueBorrowsAsync(int loanPeriodDays, int count);
        Task<List<BorrowRecord>> GetRecentPendingRequestsAsync(int count);
        Task<List<BorrowRecord>> GetUnnotifiedOverdueBorrowsAsync(int loanPeriodDays);
        Task<List<BorrowRecord>> GetUnnotifiedDueSoonBorrowsAsync(int loanPeriodDays, int dueSoonHours);
        Task<Dictionary<string, (int ActiveCount, int TotalCount)>> GetMemberBorrowCountsAsync(IEnumerable<string> memberIds);
    }
}
