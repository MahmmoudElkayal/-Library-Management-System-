using LibraryManagementSystem.Helpers;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Options;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Controllers
{
    [Authorize]
    public class BorrowController : Controller
    {
        private readonly IUnitOfWork unitOfWork;
        private readonly IBorrowService borrowService;
        private readonly UserManager<LibraryMember> userManager;
        private readonly LibrarySettings settings;
        private readonly ILogger<BorrowController> logger;

        public BorrowController(
            IUnitOfWork unitOfWork,
            IBorrowService borrowService,
            UserManager<LibraryMember> userManager,
            IOptions<LibrarySettings> settings,
            ILogger<BorrowController> logger)
        {
            this.unitOfWork = unitOfWork;
            this.borrowService = borrowService;
            this.userManager = userManager;
            this.settings = settings.Value;
            this.logger = logger;
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index(
            string? search,
            BorrowStatus? status,
            bool overdueOnly = false,
            int page = 1)
        {
            var vm = new BorrowFilterViewModel
            {
                Search = search,
                Status = status,
                OverdueOnly = overdueOnly,
                LoanPeriodDays = settings.LoanPeriodDays,
                DailyFineRate = settings.DailyFineRate,
                Records = await unitOfWork.Borrows.SearchPagedAsync(
                    search, status, overdueOnly, settings.LoanPeriodDays, page, 10)
            };
            return View("Index", vm);
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> PendingRequests()
        {
            var pending = await unitOfWork.Borrows.GetPendingRequestsAsync();
            return View("PendingRequests", pending);
        }

        [Authorize(Roles = "Member")]
        public async Task<IActionResult> MyBorrows()
        {
            var memberId = userManager.GetUserId(User) ?? "";
            var records = await unitOfWork.Borrows.GetByMemberIdAsync(memberId);
            ViewBag.LoanPeriodDays = settings.LoanPeriodDays;
            return View("MyBorrows", records);
        }

        [HttpGet]
        [Authorize(Roles = "Member")]
        public async Task<IActionResult> RequestBook(int? bookId = null)
        {
            var vm = new BorrowRequestViewModel
            {
                BookId = bookId ?? 0,
                Books = await unitOfWork.Books.GetAvailableBooksAsync()
            };
            return View("RequestBook", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Member")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestBook(BorrowRequestViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var memberId = userManager.GetUserId(User) ?? "";
                    var result = await borrowService.RequestBookAsync(vm.BookId, memberId);
                    if (result.Succeeded)
                    {
                        TempData["Success"] = result.Message;
                        return RedirectToAction(nameof(MyBorrows));
                    }

                    ModelState.AddModelError("", result.Message ?? "Unable to submit borrow request.");
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error submitting borrow request for book {BookId}.", vm.BookId);
                    ModelState.AddModelError("", "An error occurred while submitting your request. Please try again.");
                }
            }

            vm.Books = await unitOfWork.Books.GetAvailableBooksAsync();
            return View("RequestBook", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Member")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuickRequest(int bookId)
        {
            try
            {
                var memberId = userManager.GetUserId(User) ?? "";
                var result = await borrowService.RequestBookAsync(bookId, memberId);
                if (result.Succeeded)
                {
                    TempData["Success"] = result.Message;
                    return RedirectToAction(nameof(MyBorrows));
                }

                TempData["Error"] = result.Message ?? "Unable to submit borrow request.";
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error submitting quick borrow request for book {BookId}.", bookId);
                TempData["Error"] = "An error occurred while submitting your request. Please try again.";
            }

            return RedirectToAction("Details", "Books", new { id = bookId });
        }

        [HttpPost]
        [Authorize(Roles = "Member")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelRequest(int id)
        {
            var memberId = userManager.GetUserId(User) ?? "";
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

        [HttpGet]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Approve(int id)
        {
            var record = await unitOfWork.Borrows.GetByIdWithDetailsAsync(id);
            if (record == null) return NotFound();

            if (record.Status != BorrowStatus.Pending)
            {
                TempData["Error"] = "This request has already been processed.";
                return RedirectToAction(nameof(PendingRequests));
            }

            var localNow = DateTime.Now;
            var vm = new BorrowApproveViewModel
            {
                Id = record.Id,
                PickupDate = new DateTime(localNow.Year, localNow.Month, localNow.Day, localNow.Hour, localNow.Minute, 0, DateTimeKind.Local)
            };
            ViewBag.BookTitle = record.Book?.Title;
            ViewBag.MemberName = record.Member?.UserName;
            ViewBag.RequestedDate = record.RequestedDate.ToLocalDateTimeString();
            return View("Approve", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(BorrowApproveViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var result = await borrowService.ApproveRequestAsync(vm.Id, vm.PickupDate);
                    if (result.IsNotFound) return NotFound();

                    if (result.Succeeded)
                    {
                        TempData["Success"] = result.Message;
                        return RedirectToAction(nameof(PendingRequests));
                    }

                    TempData["Error"] = result.Message;
                    return RedirectToAction(nameof(PendingRequests));
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error approving borrow request {RecordId}.", vm.Id);
                    ModelState.AddModelError("", "An error occurred while approving the request. Please try again.");
                }
            }

            var record = await unitOfWork.Borrows.GetByIdWithDetailsAsync(vm.Id);
            ViewBag.BookTitle = record?.Book?.Title;
            ViewBag.MemberName = record?.Member?.UserName;
            ViewBag.RequestedDate = record?.RequestedDate.ToLocalDateTimeString();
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
            var vm = new BorrowAddViewModel
            {
                Books = await unitOfWork.Books.GetAvailableBooksAsync(),
                Members = await userManager.Users.AsNoTracking().ToListAsync()
            };
            return View("Create", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BorrowAddViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    var result = await borrowService.CreateDirectBorrowAsync(vm.BookId, vm.MemberId);
                    if (result.Succeeded)
                    {
                        TempData["Success"] = result.Message;
                        return RedirectToAction(nameof(Index));
                    }

                    ModelState.AddModelError("", result.Message ?? "Unable to create borrow record.");
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error creating direct borrow for book {BookId} and member {MemberId}.", vm.BookId, vm.MemberId);
                    ModelState.AddModelError("", "An error occurred while creating the borrow record. Please try again.");
                }
            }

            vm.Books = await unitOfWork.Books.GetAvailableBooksAsync();
            vm.Members = await userManager.Users.AsNoTracking().ToListAsync();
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
