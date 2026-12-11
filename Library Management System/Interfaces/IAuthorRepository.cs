using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Interfaces
{
    public interface IAuthorRepository : IRepository<Author>
    {
        Task<int> CountAsync();
        Task<Dictionary<int, int>> GetBookCountsByAuthorIdsAsync(IEnumerable<int> authorIds);
        Task<int> GetBookCountAsync(int authorId);
    }
}
