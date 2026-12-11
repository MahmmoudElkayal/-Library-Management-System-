using System.Security.Claims;
using LibraryManagementSystem.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    [Authorize]
    public class ReservationsController : Controller
    {
        private readonly IReservationService reservationService;

        public ReservationsController(IReservationService reservationService)
        {
            this.reservationService = reservationService;
        }

        [Authorize(Roles = "Member")]
        public async Task<IActionResult> MyReservations()
        {
            var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var vm = await reservationService.GetMemberReservationsAsync(memberId);
            return View("MyReservations", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Member")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reserve(int bookId)
        {
            var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var result = await reservationService.ReserveBookAsync(bookId, memberId);

            if (result.Succeeded)
            {
                TempData["Success"] = result.Message;
            }
            else
            {
                TempData["Error"] = result.Message;
            }

            return RedirectToAction("Details", "Books", new { id = bookId });
        }

        [HttpPost]
        [Authorize(Roles = "Member")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var memberId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var result = await reservationService.CancelReservationAsync(id, memberId);
            if (result.IsNotFound) return NotFound();

            if (result.Succeeded)
            {
                TempData["Success"] = result.Message;
            }
            else
            {
                TempData["Error"] = result.Message;
            }

            return RedirectToAction(nameof(MyReservations));
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index()
        {
            var vm = await reservationService.GetAllReservationsAsync();
            return View("Index", vm);
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelByAdmin(int id)
        {
            var result = await reservationService.AdminExpireOrCancelAsync(id);
            if (result.IsNotFound) return NotFound();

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
