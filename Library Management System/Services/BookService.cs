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
            int pageSize,
            bool includeArchived = false)
        {
            var pagedBooks = await unitOfWork.Books.SearchPagedAsync(
                search,
                categoryId,
                authorId,
                availableOnly,
                page,
                pageSize,
                includeArchived);

            var categories = await unitOfWork.Categories.GetAllAsync();
            var authors = await unitOfWork.Authors.GetAllAsync();

            var reservationCounts = await unitOfWork.Reservations.GetActiveCountsByBookIdsAsync(
                pagedBooks.Items.Select(b => b.Id));

            return new BookCatalogViewModel
            {
                Search = search,
                CategoryId = categoryId,
                AuthorId = authorId,
                AvailableOnly = availableOnly,
                IncludeArchived = includeArchived,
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
                        CategoryName = b.Category?.Name,
                        IsArchived = b.IsArchived,
                        CreatedAtUtc = b.CreatedAtUtc,
                        UpdatedAtUtc = b.UpdatedAtUtc,
                        ActiveReservationsCount = reservationCounts.GetValueOrDefault(b.Id)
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
                CategoryName = book.Category?.Name,
                IsArchived = book.IsArchived,
                CreatedAtUtc = book.CreatedAtUtc,
                UpdatedAtUtc = book.UpdatedAtUtc,
                ActiveReservationsCount = await unitOfWork.Reservations.GetActiveCountForBookAsync(id)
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
                    CategoryId = vm.CategoryId,
                    CreatedAtUtc = DateTime.UtcNow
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
                CurrentCoverImage = book.CoverImage,
                RowVersionBase64 = book.RowVersion.Length > 0 ? Convert.ToBase64String(book.RowVersion) : null
            };

            await PopulateFormLookupsAsync(vm);
            return vm;
        }

        public async Task<ServiceResult> UpdateBookAsync(BookEditViewModel vm)
        {
            Book? book = null;
            string? oldCoverImage = null;
            string? newCoverImage = null;
            try
            {
                book = await unitOfWork.Books.GetByIdAsync(vm.Id);
                if (book == null)
                {
                    return ServiceResult.NotFound("Book not found.");
                }

                oldCoverImage = book.CoverImage;

                if (book.RowVersion.Length > 0)
                {
                    if (string.IsNullOrWhiteSpace(vm.RowVersionBase64))
                    {
                        return ServiceResult.Fail(
                            "The book's concurrency token is missing. Please reload the page and try again.");
                    }

                    try
                    {
                        var originalVersion = Convert.FromBase64String(vm.RowVersionBase64);
                        unitOfWork.Books.SetOriginalRowVersion(book, originalVersion);
                    }
                    catch (FormatException)
                    {
                        return ServiceResult.Fail(
                            "The book's concurrency token is invalid. Please reload the page and try again.");
                    }
                }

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
                book.UpdatedAtUtc = DateTime.UtcNow;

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
            catch (DbUpdateConcurrencyException ex)
            {
                if (book != null && newCoverImage != null)
                {
                    book.CoverImage = oldCoverImage;
                }
                fileStorage.DeleteImage(newCoverImage, BookCoverSubfolder);
                logger.LogWarning(ex, "Concurrency conflict while updating book {BookId}.", vm.Id);
                return ServiceResult.Fail(
                    "This book was updated by another user while you were editing. Please reload and try again.");
            }
            catch (InvalidOperationException ex)
            {
                if (book != null && newCoverImage != null)
                {
                    book.CoverImage = oldCoverImage;
                }
                fileStorage.DeleteImage(newCoverImage, BookCoverSubfolder);
                return ServiceResult.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                if (book != null && newCoverImage != null)
                {
                    book.CoverImage = oldCoverImage;
                }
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

            if (await unitOfWork.Borrows.HasRecordsForBookAsync(id) ||
                await unitOfWork.Reservations.HasAnyReservationsForBookAsync(id))
            {
                return ServiceResult.Fail(
                    "Cannot delete this book because it has borrow or reservation history. Consider archiving it instead.");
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

        public async Task<ServiceResult> ArchiveBookAsync(int id)
        {
            var book = await unitOfWork.Books.GetByIdAsync(id);
            if (book == null)
            {
                return ServiceResult.NotFound("Book not found.");
            }

            if (book.IsArchived)
            {
                return ServiceResult.Ok("This book is already archived.");
            }

            book.IsArchived = true;
            book.UpdatedAtUtc = DateTime.UtcNow;
            unitOfWork.Books.Update(book);

            var activeReservations = await unitOfWork.Reservations.GetActiveByBookIdTrackedAsync(id);
            foreach (var reservation in activeReservations)
            {
                reservation.Status = ReservationStatus.Cancelled;
            }

            try
            {
                await unitOfWork.SaveChangesAsync();
                logger.LogInformation("Book {BookId} archived.", id);
                return ServiceResult.Ok("Book archived successfully.");
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(ex, "Concurrency conflict while archiving book {BookId}.", id);
                return ServiceResult.Fail(
                    "This book was updated by another user. Please reload and try again.");
            }
        }

        public async Task<ServiceResult> RestoreBookAsync(int id)
        {
            var book = await unitOfWork.Books.GetByIdAsync(id);
            if (book == null)
            {
                return ServiceResult.NotFound("Book not found.");
            }

            if (!book.IsArchived)
            {
                return ServiceResult.Ok("This book is not archived.");
            }

            book.IsArchived = false;
            book.UpdatedAtUtc = DateTime.UtcNow;
            unitOfWork.Books.Update(book);

            try
            {
                await unitOfWork.SaveChangesAsync();
                logger.LogInformation("Book {BookId} restored from archive.", id);
                return ServiceResult.Ok("Book restored successfully.");
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(ex, "Concurrency conflict while restoring book {BookId}.", id);
                return ServiceResult.Fail(
                    "This book was updated by another user. Please reload and try again.");
            }
        }
    }
}
