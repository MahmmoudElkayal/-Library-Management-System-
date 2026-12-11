using System.Security.Claims;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    [Authorize]
    public class BorrowController : Controller
    {
        private readonly IBorrowService borrowService;

        public BorrowController(IBorrowService borrowService)
        {
            this.borrowService = borrowService;
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index(
            string? search,
            BorrowStatus? status,
            bool overdueOnly = false,
            int page = 1)
        {
            var vm = await borrowService.GetBorrowsPageAsync(search, status, overdueOnly, page, 10);
            return View("Index", vm);
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> PendingRequests()
        {
            var vm = await borrowService.GetPendingRequestsAsync();
            return View("PendingRequests", vm);
        }

        [Authorize(Roles = "Member")]
        public async Task<IActionResult> MyBorrows()
        {
            var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var vm = await borrowService.GetMemberBorrowsAsync(memberId);
            return View("MyBorrows", vm);
        }

        [HttpGet]
        [Authorize(Roles = "Member")]
        public async Task<IActionResult> RequestBook(int? bookId = null)
        {
            var vm = await borrowService.GetRequestBookFormAsync(bookId);
            return View("RequestBook", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Member")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestBook(BorrowRequestViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
                var result = await borrowService.RequestBookAsync(vm.BookId, memberId);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message;
                    return RedirectToAction(nameof(MyBorrows));
                }

                ModelState.AddModelError(
                    result.FieldName ?? "",
                    result.Message ?? "Unable to submit borrow request.");
            }

            await borrowService.PopulateRequestBookFormAsync(vm);
            return View("RequestBook", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Member")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuickRequest(int bookId)
        {
            var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var result = await borrowService.RequestBookAsync(bookId, memberId);
            if (result.Succeeded)
            {
                TempData["Success"] = result.Message;
                return RedirectToAction(nameof(MyBorrows));
            }

            TempData["Error"] = result.Message ?? "Unable to submit borrow request.";
            return RedirectToAction("Details", "Books", new { id = bookId });
        }

        [HttpPost]
        [Authorize(Roles = "Member")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelRequest(int id)
        {
            var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var result = await borrowService.CancelRequestAsync(id, memberId);
            if (result.IsNotFound) return NotFound();

            if (result.Succeeded)
            {
                TempData["Success"] = result.Message;
            }
            else
            {
                TempData["Error"] = result.Message;
            }

            return RedirectToAction(nameof(MyBorrows));
        }

        [HttpPost]
        [Authorize(Roles = "Member")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Renew(int id)
        {
            var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
            var result = await borrowService.RenewBorrowAsync(id, memberId);
            if (result.IsNotFound) return NotFound();

            if (result.Succeeded)
            {
                TempData["Success"] = result.Message;
            }
            else
            {
                TempData["Error"] = result.Message;
            }

            return RedirectToAction(nameof(MyBorrows));
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Approve(int id)
        {
            var result = await borrowService.GetApproveFormAsync(id);
            if (result.IsNotFound) return NotFound();

            if (!result.Succeeded)
            {
                TempData["Error"] = result.Message;
                return RedirectToAction(nameof(PendingRequests));
            }

            return View("Approve", result.Data);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(BorrowApproveViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var result = await borrowService.ApproveRequestAsync(vm.Id, vm.PickupDate);
                if (result.IsNotFound) return NotFound();

                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message;
                }
                else
                {
                    TempData["Error"] = result.Message;
                }

                return RedirectToAction(nameof(PendingRequests));
            }

            await borrowService.PopulateApproveFormDetailsAsync(vm);
            return View("Approve", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id)
        {
            var result = await borrowService.RejectRequestAsync(id);
            if (result.IsNotFound) return NotFound();

            if (result.Succeeded)
            {
                TempData["Success"] = result.Message;
            }
            else
            {
                TempData["Error"] = result.Message;
            }

            return RedirectToAction(nameof(PendingRequests));
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create()
        {
            var vm = await borrowService.GetDirectBorrowFormAsync();
            return View("Create", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BorrowAddViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var result = await borrowService.CreateDirectBorrowAsync(vm.BookId, vm.MemberId);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message;
                    return RedirectToAction(nameof(Index));
                }

                ModelState.AddModelError(
                    result.FieldName ?? "",
                    result.Message ?? "Unable to create borrow record.");
            }

            await borrowService.PopulateDirectBorrowFormAsync(vm);
            return View("Create", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReturnBook(int id)
        {
            var result = await borrowService.ReturnBookAsync(id);
            if (result.IsNotFound) return NotFound();

            if (!result.Succeeded)
            {
                TempData["Error"] = result.Message;
            }
            else if (result.IsWarning)
            {
                TempData["Warning"] = result.Message;
            }
            else
            {
                TempData["Success"] = result.Message;
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
