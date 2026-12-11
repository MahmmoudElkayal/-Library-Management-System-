using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class CategoriesController : Controller
    {
        private readonly ICategoryService categoryService;

        public CategoriesController(ICategoryService categoryService)
        {
            this.categoryService = categoryService;
        }

        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            var categories = await categoryService.GetPagedAsync(search, page, 10);
            return View("Index", categories);
        }

        public async Task<IActionResult> Details(int id)
        {
            var category = await categoryService.GetDetailsAsync(id);
            if (category == null) return NotFound();
            return View("Details", category);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View("Create", new CategoryAddViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CategoryAddViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var result = await categoryService.CreateCategoryAsync(vm);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message ?? "Category added successfully.";
                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(
                    result.FieldName ?? string.Empty,
                    result.Message ?? "An error occurred while adding the category. Please try again.");
            }

            return View("Create", vm);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var vm = await categoryService.GetEditFormAsync(id);
            if (vm == null) return NotFound();
            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(CategoryEditViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var result = await categoryService.UpdateCategoryAsync(vm);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message ?? "Category updated successfully.";
                    return RedirectToAction(nameof(Index));
                }

                if (result.IsNotFound)
                {
                    return NotFound();
                }

                ModelState.AddModelError(
                    result.FieldName ?? string.Empty,
                    result.Message ?? "An error occurred while updating the category. Please try again.");
            }

            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var result = await categoryService.DeleteCategoryAsync(id);
            if (result.Succeeded)
            {
                TempData["Success"] = result.Message ?? "Category deleted successfully.";
            }
            else
            {
                TempData["Error"] = result.Message ?? "Unable to delete category.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
