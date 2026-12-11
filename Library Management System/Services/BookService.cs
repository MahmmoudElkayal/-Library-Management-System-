using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LibraryManagementSystem.Services
{
    public class BookService : IBookService
    {
        private const string BookCoverSubfolder = "books";

        private readonly IUnitOfWork unitOfWork;
        private readonly IFileStorageService fileStorage;
        private readonly ILogger<BookService> logger;

        public BookService(
            IUnitOfWork unitOfWork,
            IFileStorageService fileStorage,
            ILogger<BookService> logger)
        {
            this.unitOfWork = unitOfWork;
            this.fileStorage = fileStorage;
            this.logger = logger;
        }

        public async Task<BookCatalogViewModel> GetCatalogAsync(
            string? search,
            int? categoryId,
            int? authorId,
            bool availableOnly,
            int page,
            int pageSize)
        {
            var pagedBooks = await unitOfWork.Books.SearchPagedAsync(
                search,
                categoryId,
                authorId,
                availableOnly,
                page,
                pageSize);

            var categories = await unitOfWork.Categories.GetAllAsync();
            var authors = await unitOfWork.Authors.GetAllAsync();

            return new BookCatalogViewModel
            {
                Search = search,
                CategoryId = categoryId,
                AuthorId = authorId,
                AvailableOnly = availableOnly,
                Books = new PagedResult<BookListItemViewModel>
                {
                    Page = pagedBooks.Page,
                    PageSize = pagedBooks.PageSize,
                    TotalCount = pagedBooks.TotalCount,
                    Items = pagedBooks.Items.Select(b => new BookListItemViewModel
                    {
                        Id = b.Id,
                        Title = b.Title,
                        ISBN = b.ISBN,
                        CoverImage = b.CoverImage,
                        PublishedYear = b.PublishedYear,
                        TotalCopies = b.TotalCopies,
                        AvailableCopies = b.AvailableCopies,
                        AuthorName = b.Author?.Name,
                        CategoryName = b.Category?.Name
                    }).ToList()
                },
                Categories = categories
                    .OrderBy(c => c.Name)
                    .Select(c => new LookupItemViewModel { Id = c.Id, Name = c.Name })
                    .ToList(),
                Authors = authors
                    .OrderBy(a => a.Name)
                    .Select(a => new LookupItemViewModel { Id = a.Id, Name = a.Name })
                    .ToList()
            };
        }

        public async Task<BookDetailsViewModel?> GetDetailsAsync(int id)
        {
            var book = await unitOfWork.Books.GetByIdWithDetailsAsync(id);
            if (book == null)
            {
                return null;
            }

            return new BookDetailsViewModel
            {
                Id = book.Id,
                Title = book.Title,
                ISBN = book.ISBN,
                Description = book.Description,
                CoverImage = book.CoverImage,
                PublishedYear = book.PublishedYear,
                TotalCopies = book.TotalCopies,
                AvailableCopies = book.AvailableCopies,
                AuthorId = book.AuthorId,
                AuthorName = book.Author?.Name,
                CategoryId = book.CategoryId,
                CategoryName = book.Category?.Name
            };
        }

        public async Task<BookAddViewModel> GetCreateFormAsync()
        {
            var vm = new BookAddViewModel();
            await PopulateFormLookupsAsync(vm);
            return vm;
        }

        public async Task PopulateFormLookupsAsync(BookAddViewModel vm)
        {
            var authors = await unitOfWork.Authors.GetAllAsync();
            var categories = await unitOfWork.Categories.GetAllAsync();

            vm.Authors = authors
                .OrderBy(a => a.Name)
                .Select(a => new LookupItemViewModel { Id = a.Id, Name = a.Name })
                .ToList();

            vm.Categories = categories
                .OrderBy(c => c.Name)
                .Select(c => new LookupItemViewModel { Id = c.Id, Name = c.Name })
                .ToList();
        }

        public async Task<ServiceResult> CreateBookAsync(BookAddViewModel vm)
        {
            string? savedImage = null;
            try
            {
                var book = new Book
                {
                    Title = vm.Title,
                    ISBN = vm.ISBN,
                    Description = vm.Description,
                    PublishedYear = vm.PublishedYear,
                    TotalCopies = vm.TotalCopies,
                    AvailableCopies = vm.TotalCopies,
                    AuthorId = vm.AuthorId,
                    CategoryId = vm.CategoryId
                };

                if (vm.CoverImage != null && vm.CoverImage.Length > 0)
                {
                    savedImage = await fileStorage.SaveImageAsync(vm.CoverImage, BookCoverSubfolder);
                    book.CoverImage = savedImage;
                }

                await unitOfWork.Books.AddAsync(book);
                await unitOfWork.SaveChangesAsync();

                return ServiceResult.Ok("Book added successfully.");
            }
            catch (InvalidOperationException ex)
            {
                fileStorage.DeleteImage(savedImage, BookCoverSubfolder);
                return ServiceResult.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                fileStorage.DeleteImage(savedImage, BookCoverSubfolder);
                logger.LogError(ex, "Failed to create book {Title}.", vm.Title);
                return ServiceResult.Fail("An error occurred while adding the book. Please try again.");
            }
        }

        public async Task<BookEditViewModel?> GetEditFormAsync(int id)
        {
            var book = await unitOfWork.Books.GetByIdAsync(id);
            if (book == null)
            {
                return null;
            }

            var vm = new BookEditViewModel
            {
                Id = book.Id,
                Title = book.Title,
                ISBN = book.ISBN,
                Description = book.Description,
                PublishedYear = book.PublishedYear,
                TotalCopies = book.TotalCopies,
                AuthorId = book.AuthorId,
                CategoryId = book.CategoryId,
                CurrentCoverImage = book.CoverImage
            };

            await PopulateFormLookupsAsync(vm);
            return vm;
        }

        public async Task<ServiceResult> UpdateBookAsync(BookEditViewModel vm)
        {
            string? newCoverImage = null;
            try
            {
                var book = await unitOfWork.Books.GetByIdAsync(vm.Id);
                if (book == null)
                {
                    return ServiceResult.NotFound("Book not found.");
                }

                string? oldCoverImage = book.CoverImage;
                int checkedOutCopies = Math.Max(0, book.TotalCopies - book.AvailableCopies);
                if (vm.TotalCopies < checkedOutCopies)
                {
                    return ServiceResult.Fail(
                        $"Total copies cannot be less than the {checkedOutCopies} copy(ies) currently checked out.",
                        nameof(vm.TotalCopies));
                }

                book.Title = vm.Title;
                book.ISBN = vm.ISBN;
                book.Description = vm.Description;
                book.PublishedYear = vm.PublishedYear;
                book.TotalCopies = vm.TotalCopies;
                book.AvailableCopies = vm.TotalCopies - checkedOutCopies;
                book.AuthorId = vm.AuthorId;
                book.CategoryId = vm.CategoryId;

                if (vm.CoverImage != null && vm.CoverImage.Length > 0)
                {
                    newCoverImage = await fileStorage.SaveImageAsync(vm.CoverImage, BookCoverSubfolder);
                    book.CoverImage = newCoverImage;
                }

                unitOfWork.Books.Update(book);
                await unitOfWork.SaveChangesAsync();

                if (newCoverImage != null && !string.IsNullOrEmpty(oldCoverImage))
                {
                    fileStorage.DeleteImage(oldCoverImage, BookCoverSubfolder);
                }

                return ServiceResult.Ok("Book updated successfully.");
            }
            catch (InvalidOperationException ex)
            {
                fileStorage.DeleteImage(newCoverImage, BookCoverSubfolder);
                return ServiceResult.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                fileStorage.DeleteImage(newCoverImage, BookCoverSubfolder);
                logger.LogError(ex, "Failed to update book {BookId}.", vm.Id);
                return ServiceResult.Fail("An error occurred while updating the book. Please try again.");
            }
        }

        public async Task<ServiceResult> DeleteBookAsync(int id)
        {
            var book = await unitOfWork.Books.GetByIdAsync(id);
            if (book == null)
            {
                return ServiceResult.NotFound("Book not found.");
            }

            if (await unitOfWork.Borrows.HasRecordsForBookAsync(id))
            {
                return ServiceResult.Fail("Cannot delete this book because it has borrow history.");
            }

            try
            {
                var coverImage = book.CoverImage;
                unitOfWork.Books.Remove(book);
                await unitOfWork.SaveChangesAsync();

                fileStorage.DeleteImage(coverImage, BookCoverSubfolder);
                return ServiceResult.Ok("Book deleted successfully.");
            }
            catch (DbUpdateException ex)
            {
                logger.LogWarning(ex, "Database constraint prevented deleting book {BookId}.", id);
                return ServiceResult.Fail("Cannot delete this book because it is referenced by existing records.");
            }
        }
    }
}
