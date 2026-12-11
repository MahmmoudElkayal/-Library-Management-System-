using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IBookRepository : IRepository<Book>
    {
        Task<List<Book>> GetAllWithDetailsAsync();
        Task<Book?> GetByIdWithDetailsAsync(int id);
        Task<bool> HasBooksByAuthorAsync(int authorId);
        Task<bool> HasBooksInCategoryAsync(int categoryId);
        Task<PagedResult<Book>> SearchPagedAsync(string? search, int? categoryId, int? authorId, bool availableOnly, int page, int pageSize, bool includeArchived = false);
        Task<List<Book>> GetAvailableBooksAsync();
        Task<(int TotalBooks, int AvailableBooks, int TotalCopies)> GetInventoryStatsAsync();
        void SetOriginalRowVersion(Book book, byte[] rowVersion);
    }
}
