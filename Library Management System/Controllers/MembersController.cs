using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class MembersController : Controller
    {
        private readonly UserManager<LibraryMember> userManager;
        private readonly IUnitOfWork unitOfWork;

        public MembersController(UserManager<LibraryMember> userManager, IUnitOfWork unitOfWork)
        {
            this.userManager = userManager;
            this.unitOfWork = unitOfWork;
        }

        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            const int pageSize = 10;

            var query = userManager.Users.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(u =>
                    (u.UserName != null && u.UserName.Contains(term)) ||
                    (u.Email != null && u.Email.Contains(term)));
            }

            int totalCount = await query.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            int safePage = Math.Clamp(page, 1, totalPages);

            var pageUsers = await query
                .OrderBy(u => u.UserName)
                .Skip((safePage - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var pageIds = pageUsers.Select(u => u.Id).ToList();
            var borrowCounts = await unitOfWork.Borrows.GetMemberBorrowCountsAsync(pageIds);
            var unpaidTotals = await unitOfWork.Fines.GetUnpaidTotalsByMembersAsync(pageIds);
            var admins = await userManager.GetUsersInRoleAsync("Admin");
            var adminIds = admins.Select(a => a.Id).ToHashSet();

            var items = pageUsers.Select(u =>
            {
                borrowCounts.TryGetValue(u.Id, out var counts);
                unpaidTotals.TryGetValue(u.Id, out var unpaidTotal);

                return new MemberSummaryItem
                {
                    Id = u.Id,
                    UserName = u.UserName ?? "",
                    Email = u.Email,
                    Address = u.Address,
                    ProfileImage = u.ProfileImage,
                    ActiveBorrowsCount = counts.ActiveCount,
                    TotalBorrowsCount = counts.TotalCount,
                    UnpaidFinesTotal = unpaidTotal,
                    IsAdmin = adminIds.Contains(u.Id)
                };
            }).ToList();

            var vm = new MemberListViewModel
            {
                Search = search,
                Members = new PagedResult<MemberSummaryItem>
                {
                    Items = items,
                    Page = safePage,
                    PageSize = pageSize,
                    TotalCount = totalCount
                }
            };

            return View("Index", vm);
        }

        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return NotFound();

            var user = await userManager.FindByIdAsync(id);
            if (user == null) return NotFound();

            var borrows = await unitOfWork.Borrows.GetByMemberIdAsync(id);
            var fines = await unitOfWork.Fines.GetByMemberIdAsync(id);

            var vm = new MemberDetailsViewModel
            {
                Member = user,
                IsAdmin = await userManager.IsInRoleAsync(user, "Admin"),
                BorrowHistory = borrows,
                Fines = fines,
                TotalUnpaidFines = fines.Where(f => !f.IsPaid).Sum(f => f.Amount)
            };

            return View("Details", vm);
        }
    }
}
