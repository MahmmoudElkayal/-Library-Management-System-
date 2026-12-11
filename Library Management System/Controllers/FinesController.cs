using System.Security.Claims;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    [Authorize]
    public class FinesController : Controller
    {
        private readonly IFineService fineService;

        public FinesController(IFineService fineService)
        {
            this.fineService = fineService;
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index(string? search, bool? isPaid, int page = 1)
        {
            var vm = await fineService.GetFinesPageAsync(search, isPaid, page, 10);
            return View("Index", vm);
        }

        [HttpGet]
        [Authorize(Roles = "Member")]
        public async Task<IActionResult> MyFines()
        {
            var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var vm = await fineService.GetMemberFinesAsync(memberId);
            return View("MyFines", vm);
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create()
        {
            var vm = await fineService.GetCreateFormAsync();
            return View("Create", vm);
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetBorrowsForMember(string memberId)
        {
            if (string.IsNullOrWhiteSpace(memberId))
            {
                return Json(Array.Empty<object>());
            }

            var items = await fineService.GetBorrowOptionsForMemberAsync(memberId);
            return Json(items.Select(i => new { value = i.Value, text = i.Text }));
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(FineAddViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var result = await fineService.CreateFineAsync(vm);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message;
                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(
                    result.FieldName ?? "",
                    result.Message ?? "Unable to create fine.");
            }

            await fineService.PopulateCreateFormAsync(vm);
            return View("Create", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkPaid(int id)
        {
            var result = await fineService.MarkPaidAsync(id);
            if (result.IsNotFound)
            {
                TempData["Error"] = result.Message ?? "Fine not found.";
                return RedirectToAction(nameof(Index));
            }

            if (result.Succeeded)
            {
                TempData["Success"] = result.Message;
            }
            else
            {
                TempData["Error"] = result.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
