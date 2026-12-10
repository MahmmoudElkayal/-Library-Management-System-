using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class CategoriesController : Controller
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly ILogger<CategoriesController> logger;

        public CategoriesController(IUnitOfWork unitOfWork, ILogger<CategoriesController> logger)
        {
            this.unitOfWork = unitOfWork;
            this.logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            var categories = await unitOfWork.Categories.GetAllAsync();
            return View("Index", categories);
        }

        public async Task<IActionResult> Details(int id)
        {
            var category = await unitOfWork.Categories.GetByIdAsync(id);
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
                try
                {
                    var category = new Category
                    {
                        Name = vm.Name,
                        Description = vm.Description
                    };
                    await unitOfWork.Categories.AddAsync(category);
                    await unitOfWork.SaveChangesAsync();
                    TempData["Success"] = "Category added successfully.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to create category {CategoryName}.", vm.Name);
                    ModelState.AddModelError("", "An error occurred while adding the category. Please try again.");
                }
            }
            return View("Create", vm);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var category = await unitOfWork.Categories.GetByIdAsync(id);
            if (category == null) return NotFound();

            var vm = new CategoryEditViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description
            };
            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(CategoryEditViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var category = await unitOfWork.Categories.GetByIdAsync(vm.Id);
                    if (category == null) return NotFound();

                    category.Name = vm.Name;
                    category.Description = vm.Description;
                    unitOfWork.Categories.Update(category);
                    await unitOfWork.SaveChangesAsync();
                    TempData["Success"] = "Category updated successfully.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to update category {CategoryId}.", vm.Id);
                    ModelState.AddModelError("", "An error occurred while updating the category. Please try again.");
                }
            }
            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var category = await unitOfWork.Categories.GetByIdAsync(id);
            if (category == null)
            {
                TempData["Error"] = "Category not found.";
                return RedirectToAction(nameof(Index));
            }

            if (await unitOfWork.Books.HasBooksInCategoryAsync(id))
            {
                TempData["Error"] = "Cannot delete this category because there are books assigned to it.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                unitOfWork.Categories.Remove(category);
                await unitOfWork.SaveChangesAsync();
                TempData["Success"] = "Category deleted successfully.";
            }
            catch (DbUpdateException ex)
            {
                logger.LogWarning(ex, "Database constraint prevented deleting category {CategoryId}.", id);
                TempData["Error"] = "Cannot delete this category because it is referenced by existing books.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
