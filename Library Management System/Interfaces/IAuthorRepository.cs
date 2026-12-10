using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.Interfaces
{
    public interface IAuthorRepository : IRepository<Author>
    {
        Task<int> CountAsync();
    }
}
