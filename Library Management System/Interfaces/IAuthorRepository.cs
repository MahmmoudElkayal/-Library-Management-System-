using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IAuthorRepository : IRepository<Author>
    {
        Task<int> CountAsync();
        Task<Dictionary<int, int>> GetBookCountsByAuthorIdsAsync(IEnumerable<int> authorIds);
        Task<int> GetBookCountAsync(int authorId);
        Task<PagedResult<Author>> SearchPagedAsync(string? search, int page, int pageSize);
    }
}
