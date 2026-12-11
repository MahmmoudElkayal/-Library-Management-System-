using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LibraryManagementSystem.Services
{
    public class CategoryService : ICategoryService
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly ILogger<CategoryService> logger;

        public CategoryService(IUnitOfWork unitOfWork, ILogger<CategoryService> logger)
        {
            this.unitOfWork = unitOfWork;
            this.logger = logger;
        }

        public async Task<List<CategoryListItemViewModel>> GetAllAsync()
        {
            var categories = await unitOfWork.Categories.GetAllAsync();
            var counts = await unitOfWork.Categories.GetBookCountsByCategoryIdsAsync(categories.Select(c => c.Id));

            return categories
                .OrderBy(c => c.Name)
                .Select(c => new CategoryListItemViewModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    Description = c.Description,
                    BookCount = counts.GetValueOrDefault(c.Id, 0)
                })
                .ToList();
        }

        public async Task<CategoryListViewModel> GetPagedAsync(string? search, int page, int pageSize)
        {
            var pagedCategories = await unitOfWork.Categories.SearchPagedAsync(search, page, pageSize);
            var counts = await unitOfWork.Categories.GetBookCountsByCategoryIdsAsync(pagedCategories.Items.Select(c => c.Id));

            return new CategoryListViewModel
            {
                Search = search,
                Categories = new PagedResult<CategoryListItemViewModel>
                {
                    Page = pagedCategories.Page,
                    PageSize = pagedCategories.PageSize,
                    TotalCount = pagedCategories.TotalCount,
                    Items = pagedCategories.Items
                        .Select(c => new CategoryListItemViewModel
                        {
                            Id = c.Id,
                            Name = c.Name,
                            Description = c.Description,
                            BookCount = counts.GetValueOrDefault(c.Id, 0)
                        })
                        .ToList()
                }
            };
        }

        public async Task<CategoryDetailsViewModel?> GetDetailsAsync(int id)
        {
            var category = await unitOfWork.Categories.GetByIdAsync(id);
            if (category == null)
            {
                return null;
            }

            var bookCount = await unitOfWork.Categories.GetBookCountAsync(id);
            return new CategoryDetailsViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description,
                BookCount = bookCount
            };
        }

        public async Task<CategoryEditViewModel?> GetEditFormAsync(int id)
        {
            var category = await unitOfWork.Categories.GetByIdAsync(id);
            if (category == null)
            {
                return null;
            }

            return new CategoryEditViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description
            };
        }

        public async Task<ServiceResult> CreateCategoryAsync(CategoryAddViewModel vm)
        {
            try
            {
                var category = new Category
                {
                    Name = vm.Name,
                    Description = vm.Description
                };

                await unitOfWork.Categories.AddAsync(category);
                await unitOfWork.SaveChangesAsync();

                return ServiceResult.Ok("Category added successfully.");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to create category {CategoryName}.", vm.Name);
                return ServiceResult.Fail("An error occurred while adding the category. Please try again.");
            }
        }

        public async Task<ServiceResult> UpdateCategoryAsync(CategoryEditViewModel vm)
        {
            try
            {
                var category = await unitOfWork.Categories.GetByIdAsync(vm.Id);
                if (category == null)
                {
                    return ServiceResult.NotFound("Category not found.");
                }

                category.Name = vm.Name;
                category.Description = vm.Description;
                unitOfWork.Categories.Update(category);
                await unitOfWork.SaveChangesAsync();

                return ServiceResult.Ok("Category updated successfully.");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to update category {CategoryId}.", vm.Id);
                return ServiceResult.Fail("An error occurred while updating the category. Please try again.");
            }
        }

        public async Task<ServiceResult> DeleteCategoryAsync(int id)
        {
            var category = await unitOfWork.Categories.GetByIdAsync(id);
            if (category == null)
            {
                return ServiceResult.NotFound("Category not found.");
            }

            if (await unitOfWork.Books.HasBooksInCategoryAsync(id))
            {
                return ServiceResult.Fail("Cannot delete this category because there are books assigned to it.");
            }

            try
            {
                unitOfWork.Categories.Remove(category);
                await unitOfWork.SaveChangesAsync();

                return ServiceResult.Ok("Category deleted successfully.");
            }
            catch (DbUpdateException ex)
            {
                logger.LogWarning(ex, "Database constraint prevented deleting category {CategoryId}.", id);
                return ServiceResult.Fail("Cannot delete this category because it is referenced by existing books.");
            }
        }
    }
}
