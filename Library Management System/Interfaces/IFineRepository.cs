using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IFineRepository : IRepository<Fine>
    {
        Task<List<Fine>> GetAllWithDetailsAsync();
        Task<List<Fine>> GetByMemberIdAsync(string memberId);
        Task<PagedResult<Fine>> SearchPagedAsync(string? search, bool? isPaid, int page, int pageSize);
        Task<bool> HasUnpaidFinesAsync(string memberId);
        Task<(int UnpaidCount, decimal TotalUnpaidAmount)> GetUnpaidStatsAsync();
        Task<decimal> GetTotalUnpaidAmountForMemberAsync(string memberId);
        Task<Dictionary<string, decimal>> GetUnpaidTotalsByMembersAsync(IEnumerable<string> memberIds);
    }
}
