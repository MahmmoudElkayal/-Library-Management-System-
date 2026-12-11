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
        private readonly ILogger<MemberService> logger;

        public MemberService(
            UserManager<LibraryMember> userManager,
            IUnitOfWork unitOfWork,
            ILogger<MemberService> logger)
        {
            this.userManager = userManager;
            this.unitOfWork = unitOfWork;
            this.logger = logger;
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
                    IsAdmin = adminIds.Contains(u.Id),
                    IsLockedOut = u.LockoutEnd.HasValue && u.LockoutEnd.Value > DateTimeOffset.UtcNow,
                    LockoutEnd = u.LockoutEnd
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
                IsLockedOut = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow,
                LockoutEnd = user.LockoutEnd,
                BorrowHistory = borrows.Select(MapBorrowListItem).ToList(),
                Fines = fineItems,
                TotalUnpaidFines = fineItems.Where(f => !f.IsPaid).Sum(f => f.Amount)
            };
        }

        public async Task<ServiceResult> ToggleLockoutAsync(string targetUserId, string currentAdminId)
        {
            if (string.Equals(targetUserId, currentAdminId, StringComparison.Ordinal))
            {
                return ServiceResult.Fail("You cannot lock or unlock your own account.");
            }

            var user = await userManager.FindByIdAsync(targetUserId);
            if (user == null)
            {
                return ServiceResult.NotFound("Member not found.");
            }

            bool isLocked = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow;

            if (isLocked)
            {
                var unlockResult = await userManager.SetLockoutEndDateAsync(user, null);
                if (!unlockResult.Succeeded) return ServiceResult.Fail(DescribeErrors(unlockResult));

                var resetResult = await userManager.ResetAccessFailedCountAsync(user);
                if (!resetResult.Succeeded) return ServiceResult.Fail(DescribeErrors(resetResult));

                logger.LogInformation(
                    "Administrator {AdminId} unlocked account {TargetUserId}.",
                    currentAdminId, targetUserId);
                return ServiceResult.Ok("Account unlocked successfully.");
            }

            if (await userManager.IsInRoleAsync(user, "Admin"))
            {
                var admins = await userManager.GetUsersInRoleAsync("Admin");
                if (admins.Count <= 1)
                {
                    return ServiceResult.Fail("Cannot lock the last remaining administrator account.");
                }
            }

            var enableResult = await userManager.SetLockoutEnabledAsync(user, true);
            if (!enableResult.Succeeded) return ServiceResult.Fail(DescribeErrors(enableResult));

            var lockResult = await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
            if (!lockResult.Succeeded) return ServiceResult.Fail(DescribeErrors(lockResult));

            var stampResult = await userManager.UpdateSecurityStampAsync(user);
            if (!stampResult.Succeeded)
            {
                logger.LogWarning(
                    "Locked user {TargetUserId}, but security stamp update failed: {Errors}",
                    targetUserId, DescribeErrors(stampResult));
            }

            logger.LogInformation(
                "Administrator {AdminId} locked account {TargetUserId}.",
                currentAdminId, targetUserId);
            return ServiceResult.Ok("Account locked successfully.");
        }

        public async Task<ServiceResult> ToggleAdminRoleAsync(string targetUserId, string currentAdminId)
        {
            if (string.Equals(targetUserId, currentAdminId, StringComparison.Ordinal))
            {
                return ServiceResult.Fail("You cannot change your own administrator role.");
            }

            var user = await userManager.FindByIdAsync(targetUserId);
            if (user == null)
            {
                return ServiceResult.NotFound("Member not found.");
            }

            if (await userManager.IsInRoleAsync(user, "Admin"))
            {
                var admins = await userManager.GetUsersInRoleAsync("Admin");
                if (admins.Count <= 1)
                {
                    return ServiceResult.Fail("Cannot demote the last remaining administrator.");
                }

                if (!await userManager.IsInRoleAsync(user, "Member"))
                {
                    var addMemberResult = await userManager.AddToRoleAsync(user, "Member");
                    if (!addMemberResult.Succeeded) return ServiceResult.Fail(DescribeErrors(addMemberResult));
                }

                var removeResult = await userManager.RemoveFromRoleAsync(user, "Admin");
                if (!removeResult.Succeeded) return ServiceResult.Fail(DescribeErrors(removeResult));

                var stampResult = await userManager.UpdateSecurityStampAsync(user);
                if (!stampResult.Succeeded)
                {
                    logger.LogWarning(
                        "Removed Admin role from {TargetUserId}, but security stamp update failed: {Errors}",
                        targetUserId, DescribeErrors(stampResult));
                }

                logger.LogInformation(
                    "Administrator {AdminId} removed administrator privileges from user {TargetUserId}.",
                    currentAdminId, targetUserId);
                return ServiceResult.Ok("Administrator privileges removed.");
            }

            var addResult = await userManager.AddToRoleAsync(user, "Admin");
            if (!addResult.Succeeded) return ServiceResult.Fail(DescribeErrors(addResult));

            var promoteStampResult = await userManager.UpdateSecurityStampAsync(user);
            if (!promoteStampResult.Succeeded)
            {
                logger.LogWarning(
                    "Promoted user {TargetUserId} to Admin, but security stamp update failed: {Errors}",
                    targetUserId, DescribeErrors(promoteStampResult));
            }

            logger.LogInformation(
                "Administrator {AdminId} promoted user {TargetUserId} to Administrator.",
                currentAdminId, targetUserId);
            return ServiceResult.Ok("Member promoted to Administrator.");
        }

        private static string DescribeErrors(IdentityResult result)
        {
            var description = string.Join(" ", result.Errors.Select(e => e.Description));
            return string.IsNullOrWhiteSpace(description)
                ? "The operation could not be completed. Please try again."
                : description;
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
