using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LibraryManagementSystem.Services
{
    public class AuthorService : IAuthorService
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly ILogger<AuthorService> logger;

        public AuthorService(IUnitOfWork unitOfWork, ILogger<AuthorService> logger)
        {
            this.unitOfWork = unitOfWork;
            this.logger = logger;
        }

        public async Task<List<AuthorListItemViewModel>> GetAllAsync()
        {
            var authors = await unitOfWork.Authors.GetAllAsync();
            var counts = await unitOfWork.Authors.GetBookCountsByAuthorIdsAsync(authors.Select(a => a.Id));

            return authors
                .OrderBy(a => a.Name)
                .Select(a => new AuthorListItemViewModel
                {
                    Id = a.Id,
                    Name = a.Name,
                    Bio = a.Bio,
                    BookCount = counts.GetValueOrDefault(a.Id, 0)
                })
                .ToList();
        }

        public async Task<AuthorListViewModel> GetPagedAsync(string? search, int page, int pageSize)
        {
            var pagedAuthors = await unitOfWork.Authors.SearchPagedAsync(search, page, pageSize);
            var counts = await unitOfWork.Authors.GetBookCountsByAuthorIdsAsync(pagedAuthors.Items.Select(a => a.Id));

            return new AuthorListViewModel
            {
                Search = search,
                Authors = new PagedResult<AuthorListItemViewModel>
                {
                    Page = pagedAuthors.Page,
                    PageSize = pagedAuthors.PageSize,
                    TotalCount = pagedAuthors.TotalCount,
                    Items = pagedAuthors.Items
                        .Select(a => new AuthorListItemViewModel
                        {
                            Id = a.Id,
                            Name = a.Name,
                            Bio = a.Bio,
                            BookCount = counts.GetValueOrDefault(a.Id, 0)
                        })
                        .ToList()
                }
            };
        }

        public async Task<AuthorDetailsViewModel?> GetDetailsAsync(int id)
        {
            var author = await unitOfWork.Authors.GetByIdAsync(id);
            if (author == null)
            {
                return null;
            }

            var bookCount = await unitOfWork.Authors.GetBookCountAsync(id);
            return new AuthorDetailsViewModel
            {
                Id = author.Id,
                Name = author.Name,
                Bio = author.Bio,
                BookCount = bookCount
            };
        }

        public async Task<AuthorEditViewModel?> GetEditFormAsync(int id)
        {
            var author = await unitOfWork.Authors.GetByIdAsync(id);
            if (author == null)
            {
                return null;
            }

            return new AuthorEditViewModel
            {
                Id = author.Id,
                Name = author.Name,
                Bio = author.Bio
            };
        }

        public async Task<ServiceResult> CreateAuthorAsync(AuthorAddViewModel vm)
        {
            try
            {
                var author = new Author
                {
                    Name = vm.Name,
                    Bio = vm.Bio
                };

                await unitOfWork.Authors.AddAsync(author);
                await unitOfWork.SaveChangesAsync();

                return ServiceResult.Ok("Author added successfully.");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to create author {AuthorName}.", vm.Name);
                return ServiceResult.Fail("An error occurred while adding the author. Please try again.");
            }
        }

        public async Task<ServiceResult> UpdateAuthorAsync(AuthorEditViewModel vm)
        {
            try
            {
                var author = await unitOfWork.Authors.GetByIdAsync(vm.Id);
                if (author == null)
                {
                    return ServiceResult.NotFound("Author not found.");
                }

                author.Name = vm.Name;
                author.Bio = vm.Bio;
                unitOfWork.Authors.Update(author);
                await unitOfWork.SaveChangesAsync();

                return ServiceResult.Ok("Author updated successfully.");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to update author {AuthorId}.", vm.Id);
                return ServiceResult.Fail("An error occurred while updating the author. Please try again.");
            }
        }

        public async Task<ServiceResult> DeleteAuthorAsync(int id)
        {
            var author = await unitOfWork.Authors.GetByIdAsync(id);
            if (author == null)
            {
                return ServiceResult.NotFound("Author not found.");
            }

            if (await unitOfWork.Books.HasBooksByAuthorAsync(id))
            {
                return ServiceResult.Fail("Cannot delete this author because there are books assigned to them.");
            }

            try
            {
                unitOfWork.Authors.Remove(author);
                await unitOfWork.SaveChangesAsync();

                return ServiceResult.Ok("Author deleted successfully.");
            }
            catch (DbUpdateException ex)
            {
                logger.LogWarning(ex, "Database constraint prevented deleting author {AuthorId}.", id);
                return ServiceResult.Fail("Cannot delete this author because they are referenced by existing books.");
            }
        }
    }
}
