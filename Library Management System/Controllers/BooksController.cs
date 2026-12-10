using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers
{
    public class BooksController : Controller
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly IFileStorageService fileStorage;
        private readonly ILogger<BooksController> logger;

        public BooksController(
            IUnitOfWork unitOfWork,
            IFileStorageService fileStorage,
            ILogger<BooksController> logger)
        {
            this.unitOfWork = unitOfWork;
            this.fileStorage = fileStorage;
            this.logger = logger;
        }

        public async Task<IActionResult> Index(
            string? search,
            int? categoryId,
            int? authorId,
            bool availableOnly = false,
            int page = 1)
        {
            var vm = new BookCatalogViewModel
            {
                Search = search,
                CategoryId = categoryId,
                AuthorId = authorId,
                AvailableOnly = availableOnly,
                Books = await unitOfWork.Books.SearchPagedAsync(search, categoryId, authorId, availableOnly, page, 10),
                Categories = await unitOfWork.Categories.GetAllAsync(),
                Authors = await unitOfWork.Authors.GetAllAsync()
            };
            return View("Index", vm);
        }

        public async Task<IActionResult> Details(int id)
        {
            var book = await unitOfWork.Books.GetByIdWithDetailsAsync(id);
            if (book == null) return NotFound();
            return View("Details", book);
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create()
        {
            var vm = new BookAddViewModel
            {
                Authors = await unitOfWork.Authors.GetAllAsync(),
                Categories = await unitOfWork.Categories.GetAllAsync()
            };
            return View("Create", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BookAddViewModel vm)
        {
            if (ModelState.IsValid)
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
                        savedImage = await fileStorage.SaveImageAsync(vm.CoverImage, "books");
                        book.CoverImage = savedImage;
                    }

                    await unitOfWork.Books.AddAsync(book);
                    await unitOfWork.SaveChangesAsync();
                    TempData["Success"] = "Book added successfully.";
                    return RedirectToAction(nameof(Index));
                }
                catch (InvalidOperationException ex)
                {
                    fileStorage.DeleteImage(savedImage, "books");
                    ModelState.AddModelError("", ex.Message);
                }
                catch (Exception ex)
                {
                    fileStorage.DeleteImage(savedImage, "books");
                    logger.LogError(ex, "Failed to create book {Title}.", vm.Title);
                    ModelState.AddModelError("", "An error occurred while adding the book. Please try again.");
                }
            }

            vm.Authors = await unitOfWork.Authors.GetAllAsync();
            vm.Categories = await unitOfWork.Categories.GetAllAsync();
            return View("Create", vm);
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int id)
        {
            var book = await unitOfWork.Books.GetByIdAsync(id);
            if (book == null) return NotFound();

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
                Authors = await unitOfWork.Authors.GetAllAsync(),
                Categories = await unitOfWork.Categories.GetAllAsync()
            };
            return View("Edit", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(BookEditViewModel vm)
        {
            string? oldCoverImage = vm.CurrentCoverImage;

            if (ModelState.IsValid)
            {
                string? newCoverImage = null;
                try
                {
                    var book = await unitOfWork.Books.GetByIdAsync(vm.Id);
                    if (book == null) return NotFound();

                    oldCoverImage = book.CoverImage;

                    int checkedOutCopies = Math.Max(0, book.TotalCopies - book.AvailableCopies);
                    if (vm.TotalCopies < checkedOutCopies)
                    {
                        ModelState.AddModelError(
                            nameof(vm.TotalCopies),
                            $"Total copies cannot be less than the {checkedOutCopies} copy(ies) currently checked out.");
                    }
                    else
                    {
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
                            newCoverImage = await fileStorage.SaveImageAsync(vm.CoverImage, "books");
                            book.CoverImage = newCoverImage;
                        }

                        unitOfWork.Books.Update(book);
                        await unitOfWork.SaveChangesAsync();

                        if (newCoverImage != null && !string.IsNullOrEmpty(oldCoverImage))
                        {
                            fileStorage.DeleteImage(oldCoverImage, "books");
                        }

                        TempData["Success"] = "Book updated successfully.";
                        return RedirectToAction(nameof(Index));
                    }
                }
                catch (InvalidOperationException ex)
                {
                    fileStorage.DeleteImage(newCoverImage, "books");
                    ModelState.AddModelError("", ex.Message);
                }
                catch (Exception ex)
                {
                    fileStorage.DeleteImage(newCoverImage, "books");
                    logger.LogError(ex, "Failed to update book {BookId}.", vm.Id);
                    ModelState.AddModelError("", "An error occurred while updating the book. Please try again.");
                }
            }

            vm.CurrentCoverImage = oldCoverImage;
            vm.Authors = await unitOfWork.Authors.GetAllAsync();
            vm.Categories = await unitOfWork.Categories.GetAllAsync();
            return View("Edit", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var book = await unitOfWork.Books.GetByIdAsync(id);
            if (book == null)
            {
                TempData["Error"] = "Book not found.";
                return RedirectToAction(nameof(Index));
            }

            if (await unitOfWork.Borrows.HasRecordsForBookAsync(id))
            {
                TempData["Error"] = "Cannot delete this book because it has borrow history.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var coverImage = book.CoverImage;
                unitOfWork.Books.Remove(book);
                await unitOfWork.SaveChangesAsync();

                fileStorage.DeleteImage(coverImage, "books");
                TempData["Success"] = "Book deleted successfully.";
            }
            catch (DbUpdateException ex)
            {
                logger.LogWarning(ex, "Database constraint prevented deleting book {BookId}.", id);
                TempData["Error"] = "Cannot delete this book because it is referenced by existing records.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
