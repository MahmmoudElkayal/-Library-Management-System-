using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers
{
    [Authorize]
    public class FinesController : Controller
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly UserManager<LibraryMember> userManager;
        private readonly ILogger<FinesController> logger;

        public FinesController(
            IUnitOfWork unitOfWork,
            UserManager<LibraryMember> userManager,
            ILogger<FinesController> logger)
        {
            this.unitOfWork = unitOfWork;
            this.userManager = userManager;
            this.logger = logger;
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index(string? search, bool? isPaid, int page = 1)
        {
            var (_, totalUnpaid) = await unitOfWork.Fines.GetUnpaidStatsAsync();
            var vm = new FineFilterViewModel
            {
                Search = search,
                IsPaid = isPaid,
                TotalUnpaidAmount = totalUnpaid,
                Fines = await unitOfWork.Fines.SearchPagedAsync(search, isPaid, page, 10)
            };
            return View("Index", vm);
        }

        [HttpGet]
        [Authorize(Roles = "Member")]
        public async Task<IActionResult> MyFines()
        {
            var memberId = userManager.GetUserId(User) ?? "";
            var fines = await unitOfWork.Fines.GetByMemberIdAsync(memberId);

            var vm = new MyFinesViewModel
            {
                Fines = fines,
                TotalUnpaidAmount = fines.Where(f => !f.IsPaid).Sum(f => f.Amount),
                TotalPaidAmount = fines.Where(f => f.IsPaid).Sum(f => f.Amount)
            };
            return View("MyFines", vm);
        }

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create()
        {
            var vm = new FineAddViewModel();
            await LoadCreateDropdownsAsync(vm);
            return View("Create", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(FineAddViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var borrowRecord = await unitOfWork.Borrows.GetByIdAsync(vm.BorrowRecordId);
                    if (borrowRecord == null)
                    {
                        ModelState.AddModelError(nameof(vm.BorrowRecordId), "Selected borrow record was not found.");
                    }
                    else if (!string.Equals(borrowRecord.MemberId, vm.MemberId, StringComparison.Ordinal))
                    {
                        ModelState.AddModelError(nameof(vm.BorrowRecordId), "Selected borrow record does not belong to the chosen member.");
                    }
                    else
                    {
                        var fine = new Fine
                        {
                            Amount = vm.Amount,
                            IsPaid = false,
                            CreatedDate = DateTime.UtcNow,
                            Reason = string.IsNullOrWhiteSpace(vm.Reason) ? "Manual fine" : vm.Reason.Trim(),
                            BorrowRecordId = vm.BorrowRecordId,
                            MemberId = vm.MemberId
                        };
                        await unitOfWork.Fines.AddAsync(fine);
                        await unitOfWork.SaveChangesAsync();
                        TempData["Success"] = "Fine created successfully.";
                        return RedirectToAction(nameof(Index));
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to create fine for member {MemberId} and borrow record {BorrowRecordId}.", vm.MemberId, vm.BorrowRecordId);
                    ModelState.AddModelError("", "An error occurred while creating the fine. Please try again.");
                }
            }

            await LoadCreateDropdownsAsync(vm);
            return View("Create", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkPaid(int id)
        {
            var fine = await unitOfWork.Fines.GetByIdAsync(id);
            if (fine == null)
            {
                TempData["Error"] = "Fine not found.";
                return RedirectToAction(nameof(Index));
            }

            if (fine.IsPaid)
            {
                TempData["Error"] = "This fine is already marked as paid.";
                return RedirectToAction(nameof(Index));
            }

            fine.IsPaid = true;
            fine.PaidDate = DateTime.UtcNow;
            unitOfWork.Fines.Update(fine);
            await unitOfWork.SaveChangesAsync();
            TempData["Success"] = "Fine marked as paid.";
            return RedirectToAction(nameof(Index));
        }

        private async Task LoadCreateDropdownsAsync(FineAddViewModel vm)
        {
            vm.Members = await userManager.Users.AsNoTracking().ToListAsync();
            var borrows = await unitOfWork.Borrows.GetAllWithDetailsAsync();
            vm.BorrowRecordOptions = borrows
                .Select(br => new SelectListItem
                {
                    Value = br.Id.ToString(),
                    Text = $"#{br.Id} - {br.Book?.Title ?? "Unknown Book"} ({br.Member?.UserName ?? "Unknown Member"})"
                })
                .ToList();
        }
    }
}
