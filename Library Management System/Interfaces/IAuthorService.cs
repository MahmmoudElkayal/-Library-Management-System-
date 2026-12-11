using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface IAuthorService
    {
        Task<List<AuthorListItemViewModel>> GetAllAsync();
        Task<AuthorDetailsViewModel?> GetDetailsAsync(int id);
        Task<AuthorEditViewModel?> GetEditFormAsync(int id);
        Task<ServiceResult> CreateAuthorAsync(AuthorAddViewModel vm);
        Task<ServiceResult> UpdateAuthorAsync(AuthorEditViewModel vm);
        Task<ServiceResult> DeleteAuthorAsync(int id);
    }
}
