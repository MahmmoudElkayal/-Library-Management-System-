using System.Security.Claims;
using LibraryManagementSystem.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class MembersController : Controller
    {
        private readonly IMemberService memberService;

        public MembersController(IMemberService memberService)
        {
            this.memberService = memberService;
        }

        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            const int pageSize = 10;
            var vm = await memberService.GetMembersPageAsync(search, page, pageSize);
            return View("Index", vm);
        }

        public async Task<IActionResult> Details(string id)
        {
            var vm = await memberService.GetMemberDetailsAsync(id);
            if (vm == null) return NotFound();

            return View("Details", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleLockout(string id, bool fromDetails = false)
        {
            var currentAdminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var result = await memberService.ToggleLockoutAsync(id, currentAdminId);

            if (result.IsNotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["Success"] = result.Message;
            }
            else
            {
                TempData["Error"] = result.Message;
            }

            return fromDetails
                ? RedirectToAction(nameof(Details), new { id })
                : RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleAdminRole(string id, bool fromDetails = false)
        {
            var currentAdminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
            var result = await memberService.ToggleAdminRoleAsync(id, currentAdminId);

            if (result.IsNotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["Success"] = result.Message;
            }
            else
            {
                TempData["Error"] = result.Message;
            }

            return fromDetails
                ? RedirectToAction(nameof(Details), new { id })
                : RedirectToAction(nameof(Index));
        }
    }
}
