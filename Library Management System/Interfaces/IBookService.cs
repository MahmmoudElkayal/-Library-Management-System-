using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IBookService
    {
        Task<BookCatalogViewModel> GetCatalogAsync(
            string? search,
            int? categoryId,
            int? authorId,
            bool availableOnly,
            int page,
            int pageSize,
            bool includeArchived = false);

        Task<BookDetailsViewModel?> GetDetailsAsync(int id);
        Task<BookAddViewModel> GetCreateFormAsync();
        Task PopulateFormLookupsAsync(BookAddViewModel vm);
        Task<ServiceResult> CreateBookAsync(BookAddViewModel vm);
        Task<BookEditViewModel?> GetEditFormAsync(int id);
        Task<ServiceResult> UpdateBookAsync(BookEditViewModel vm);
        Task<ServiceResult> DeleteBookAsync(int id);
        Task<ServiceResult> ArchiveBookAsync(int id);
        Task<ServiceResult> RestoreBookAsync(int id);
    }
}
