using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    public class BooksController : Controller
    {
        private readonly IBookService bookService;

        public BooksController(IBookService bookService)
        {
            this.bookService = bookService;
        }

        public async Task<IActionResult> Index(
            string? search,
            int? categoryId,
            int? authorId,
            bool availableOnly = false,
            bool includeArchived = false,
            int page = 1)
        {
            bool effectiveIncludeArchived = includeArchived && User.IsInRole("Admin");
            var vm = await bookService.GetCatalogAsync(
                search,
                categoryId,
                authorId,
                availableOnly,
                page,
                10,
                effectiveIncludeArchived);
            return View("Index", vm);
        }

        public async Task<IActionResult> Details(int id)
        {
            var book = await bookService.GetDetailsAsync(id);
            if (book == null) return NotFound();
            return View("Details", book);
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create()
        {
            var vm = await bookService.GetCreateFormAsync();
            return View("Create", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BookAddViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var result = await bookService.CreateBookAsync(vm);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message ?? "Book added successfully.";
                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(
                    result.FieldName ?? string.Empty,
                    result.Message ?? "An error occurred while adding the book. Please try again.");
            }

            await bookService.PopulateFormLookupsAsync(vm);
            return View("Create", vm);
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(int id)
        {
            var vm = await bookService.GetEditFormAsync(id);
            if (vm == null) return NotFound();
            return View("Edit", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(BookEditViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var result = await bookService.UpdateBookAsync(vm);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message ?? "Book updated successfully.";
                    return RedirectToAction(nameof(Index));
                }

                if (result.IsNotFound)
                {
                    return NotFound();
                }

                ModelState.AddModelError(
                    result.FieldName ?? string.Empty,
                    result.Message ?? "An error occurred while updating the book. Please try again.");
            }

            var existing = await bookService.GetEditFormAsync(vm.Id);
            vm.CurrentCoverImage = existing?.CurrentCoverImage ?? vm.CurrentCoverImage;
            await bookService.PopulateFormLookupsAsync(vm);
            return View("Edit", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await bookService.DeleteBookAsync(id);
            if (result.Succeeded)
            {
                TempData["Success"] = result.Message ?? "Book deleted successfully.";
            }
            else
            {
                TempData["Error"] = result.Message ?? "Unable to delete book.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Archive(int id)
        {
            var result = await bookService.ArchiveBookAsync(id);
            if (result.IsNotFound) return NotFound();

            if (result.Succeeded)
            {
                TempData["Success"] = result.Message ?? "Book archived successfully.";
            }
            else
            {
                TempData["Error"] = result.Message ?? "Unable to archive book.";
            }

            return RedirectToAction(nameof(Index), new { includeArchived = true });
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restore(int id)
        {
            var result = await bookService.RestoreBookAsync(id);
            if (result.IsNotFound) return NotFound();

            if (result.Succeeded)
            {
                TempData["Success"] = result.Message ?? "Book restored successfully.";
            }
            else
            {
                TempData["Error"] = result.Message ?? "Unable to restore book.";
            }

            return RedirectToAction(nameof(Index), new { includeArchived = true });
        }
    }
}
