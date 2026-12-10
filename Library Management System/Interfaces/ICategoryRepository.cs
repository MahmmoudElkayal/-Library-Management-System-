using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Interfaces
{
    public interface ICategoryRepository : IRepository<Category>
    {
        Task<int> CountAsync();
    }
}
