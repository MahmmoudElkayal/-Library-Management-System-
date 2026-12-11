using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface ICategoryRepository : IRepository<Category>
    {
        Task<int> CountAsync();
        Task<Dictionary<int, int>> GetBookCountsByCategoryIdsAsync(IEnumerable<int> categoryIds);
        Task<int> GetBookCountAsync(int categoryId);
        Task<PagedResult<Category>> SearchPagedAsync(string? search, int page, int pageSize);
    }
}
