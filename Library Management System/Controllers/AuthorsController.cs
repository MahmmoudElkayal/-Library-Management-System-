using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AuthorsController : Controller
    {
        private readonly IAuthorService authorService;

        public AuthorsController(IAuthorService authorService)
        {
            this.authorService = authorService;
        }

        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            var authors = await authorService.GetPagedAsync(search, page, 10);
            return View("Index", authors);
        }

        public async Task<IActionResult> Details(int id)
        {
            var author = await authorService.GetDetailsAsync(id);
            if (author == null) return NotFound();
            return View("Details", author);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View("Create", new AuthorAddViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AuthorAddViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var result = await authorService.CreateAuthorAsync(vm);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message ?? "Author added successfully.";
                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(
                    result.FieldName ?? string.Empty,
                    result.Message ?? "An error occurred while adding the author. Please try again.");
            }

            return View("Create", vm);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var vm = await authorService.GetEditFormAsync(id);
            if (vm == null) return NotFound();
            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AuthorEditViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var result = await authorService.UpdateAuthorAsync(vm);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message ?? "Author updated successfully.";
                    return RedirectToAction(nameof(Index));
                }

                if (result.IsNotFound)
                {
                    return NotFound();
                }

                ModelState.AddModelError(
                    result.FieldName ?? string.Empty,
                    result.Message ?? "An error occurred while updating the author. Please try again.");
            }

            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await authorService.DeleteAuthorAsync(id);
            if (result.Succeeded)
            {
                TempData["Success"] = result.Message ?? "Author deleted successfully.";
            }
            else
            {
                TempData["Error"] = result.Message ?? "Unable to delete author.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
