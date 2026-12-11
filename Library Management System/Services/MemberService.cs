using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Services
{
    public class MemberService : IMemberService
    {
        private readonly UserManager<LibraryMember> userManager;
        private readonly IUnitOfWork unitOfWork;

        public MemberService(UserManager<LibraryMember> userManager, IUnitOfWork unitOfWork)
        {
            this.userManager = userManager;
            this.unitOfWork = unitOfWork;
        }

        public async Task<MemberListViewModel> GetMembersPageAsync(string? search, int page, int pageSize)
        {
            int safePageSize = pageSize < 1 ? 10 : pageSize;

            var query = userManager.Users.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(u =>
                    (u.UserName != null && u.UserName.Contains(term)) ||
                    (u.Email != null && u.Email.Contains(term)));
            }

            int totalCount = await query.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)safePageSize));
            int safePage = Math.Clamp(page, 1, totalPages);

            var pageUsers = await query
                .OrderBy(u => u.UserName)
                .Skip((safePage - 1) * safePageSize)
                .Take(safePageSize)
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
                    UserName = u.UserName ?? string.Empty,
                    Email = u.Email,
                    Address = u.Address,
                    ProfileImage = u.ProfileImage,
                    ActiveBorrowsCount = counts.ActiveCount,
                    TotalBorrowsCount = counts.TotalCount,
                    UnpaidFinesTotal = unpaidTotal,
                    IsAdmin = adminIds.Contains(u.Id)
                };
            }).ToList();

            return new MemberListViewModel
            {
                Search = search,
                Members = new PagedResult<MemberSummaryItem>
                {
                    Items = items,
                    Page = safePage,
                    PageSize = safePageSize,
                    TotalCount = totalCount
                }
            };
        }

        public async Task<MemberDetailsViewModel?> GetMemberDetailsAsync(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            var user = await userManager.FindByIdAsync(id);
            if (user == null)
            {
                return null;
            }

            var borrows = await unitOfWork.Borrows.GetByMemberIdAsync(id);
            var fines = await unitOfWork.Fines.GetByMemberIdAsync(id);

            var fineItems = fines.Select(MapFineListItem).ToList();

            return new MemberDetailsViewModel
            {
                Id = user.Id,
                UserName = user.UserName ?? string.Empty,
                Email = user.Email,
                Address = user.Address,
                ProfileImage = user.ProfileImage,
                IsAdmin = await userManager.IsInRoleAsync(user, "Admin"),
                BorrowHistory = borrows.Select(MapBorrowListItem).ToList(),
                Fines = fineItems,
                TotalUnpaidFines = fineItems.Where(f => !f.IsPaid).Sum(f => f.Amount)
            };
        }

        private static BorrowListItemViewModel MapBorrowListItem(BorrowRecord br) =>
            new()
            {
                Id = br.Id,
                BookId = br.BookId,
                BookTitle = br.Book?.Title ?? string.Empty,
                MemberId = br.MemberId,
                MemberName = br.Member?.UserName ?? string.Empty,
                RequestedDate = br.RequestedDate,
                BorrowDate = br.BorrowDate,
                DueDate = br.DueDate,
                ReturnDate = br.ReturnDate,
                Status = br.Status
            };

        private static FineListItemViewModel MapFineListItem(Fine f) =>
            new()
            {
                Id = f.Id,
                BorrowRecordId = f.BorrowRecordId,
                BookTitle = f.BorrowRecord?.Book?.Title,
                MemberId = f.MemberId,
                MemberName = f.Member?.UserName ?? string.Empty,
                Amount = f.Amount,
                IsPaid = f.IsPaid,
                CreatedDate = f.CreatedDate,
                PaidDate = f.PaidDate,
                Reason = f.Reason
            };
    }
}
