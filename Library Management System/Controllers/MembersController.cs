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
    }
}
