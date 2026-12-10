using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AuthorsController : Controller
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly ILogger<AuthorsController> logger;

        public AuthorsController(IUnitOfWork unitOfWork, ILogger<AuthorsController> logger)
        {
            this.unitOfWork = unitOfWork;
            this.logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            var authors = await unitOfWork.Authors.GetAllAsync();
            return View("Index", authors);
        }

        public async Task<IActionResult> Details(int id)
        {
            var author = await unitOfWork.Authors.GetByIdAsync(id);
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
                try
                {
                    var author = new Author
                    {
                        Name = vm.Name,
                        Bio = vm.Bio
                    };
                    await unitOfWork.Authors.AddAsync(author);
                    await unitOfWork.SaveChangesAsync();
                    TempData["Success"] = "Author added successfully.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to create author {AuthorName}.", vm.Name);
                    ModelState.AddModelError("", "An error occurred while adding the author. Please try again.");
                }
            }
            return View("Create", vm);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var author = await unitOfWork.Authors.GetByIdAsync(id);
            if (author == null) return NotFound();

            var vm = new AuthorEditViewModel
            {
                Id = author.Id,
                Name = author.Name,
                Bio = author.Bio
            };
            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AuthorEditViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var author = await unitOfWork.Authors.GetByIdAsync(vm.Id);
                    if (author == null) return NotFound();

                    author.Name = vm.Name;
                    author.Bio = vm.Bio;
                    unitOfWork.Authors.Update(author);
                    await unitOfWork.SaveChangesAsync();
                    TempData["Success"] = "Author updated successfully.";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to update author {AuthorId}.", vm.Id);
                    ModelState.AddModelError("", "An error occurred while updating the author. Please try again.");
                }
            }
            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var author = await unitOfWork.Authors.GetByIdAsync(id);
            if (author == null)
            {
                TempData["Error"] = "Author not found.";
                return RedirectToAction(nameof(Index));
            }

            if (await unitOfWork.Books.HasBooksByAuthorAsync(id))
            {
                TempData["Error"] = "Cannot delete this author because there are books assigned to them.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                unitOfWork.Authors.Remove(author);
                await unitOfWork.SaveChangesAsync();
                TempData["Success"] = "Author deleted successfully.";
            }
            catch (DbUpdateException ex)
            {
                logger.LogWarning(ex, "Database constraint prevented deleting author {AuthorId}.", id);
                TempData["Error"] = "Cannot delete this author because they are referenced by existing books.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
