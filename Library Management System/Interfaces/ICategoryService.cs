using LibraryManagementSystem.Services;
using LibraryManagementSystem.ViewModels;

namespace LibraryManagementSystem.Interfaces
{
    public interface ICategoryService
    {
        Task<List<CategoryListItemViewModel>> GetAllAsync();
        Task<CategoryListViewModel> GetPagedAsync(string? search, int page, int pageSize);
        Task<CategoryDetailsViewModel?> GetDetailsAsync(int id);
        Task<CategoryEditViewModel?> GetEditFormAsync(int id);
        Task<ServiceResult> CreateCategoryAsync(CategoryAddViewModel vm);
        Task<ServiceResult> UpdateCategoryAsync(CategoryEditViewModel vm);
        Task<ServiceResult> DeleteCategoryAsync(int id);
    }
}
