using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IAuthorService
    {
        Task<List<AuthorListItemViewModel>> GetAllAsync();
        Task<AuthorListViewModel> GetPagedAsync(string? search, int page, int pageSize);
        Task<AuthorDetailsViewModel?> GetDetailsAsync(int id);
        Task<AuthorEditViewModel?> GetEditFormAsync(int id);
        Task<ServiceResult> CreateAuthorAsync(AuthorAddViewModel vm);
        Task<ServiceResult> UpdateAuthorAsync(AuthorEditViewModel vm);
        Task<ServiceResult> DeleteAuthorAsync(int id);
    }
}
