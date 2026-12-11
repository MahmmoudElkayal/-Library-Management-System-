using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagementSystem.Controllers
{
    [Authorize]
    public class MemberController : Controller
    {
        private readonly UserManager<LibraryMember> userManager;
        private readonly SignInManager<LibraryMember> signInManager;
        private readonly IFileStorageService fileStorage;
        private readonly ILogger<MemberController> logger;

        public MemberController(
            UserManager<LibraryMember> userManager,
            SignInManager<LibraryMember> signInManager,
            IFileStorageService fileStorage,
            ILogger<MemberController> logger)
        {
            this.userManager = userManager;
            this.signInManager = signInManager;
            this.fileStorage = fileStorage;
            this.logger = logger;
        }

        [HttpGet]
        public IActionResult ChangePassword() => View("ChangePassword", new ChangePasswordViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel vm)
        {
            if (!ModelState.IsValid) return View("ChangePassword", vm);

            var user = await userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var result = await userManager.ChangePasswordAsync(user, vm.CurrentPassword, vm.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }

                return View("ChangePassword", vm);
            }

            await signInManager.RefreshSignInAsync(user);
            TempData["Success"] = "Password changed successfully.";
            return RedirectToAction(nameof(Profile));
        }

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var user = await userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var vm = new EditProfileViewModel
            {
                UserName = user.UserName ?? "",
                Email = user.Email,
                Address = user.Address,
                CurrentProfileImage = user.ProfileImage
            };
            return View("Profile", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(EditProfileViewModel vm)
        {
            var user = await userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var oldImage = user.ProfileImage;

            if (ModelState.IsValid)
            {
                var trimmedUserName = vm.UserName.Trim();
                var trimmedEmail = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email.Trim();

                bool usernameChanged = !string.Equals(user.UserName, trimmedUserName, StringComparison.OrdinalIgnoreCase);
                bool emailChanged = trimmedEmail != null && !string.Equals(user.Email, trimmedEmail, StringComparison.OrdinalIgnoreCase);

                if (usernameChanged)
                {
                    user.UserName = trimmedUserName;
                }

                if (emailChanged)
                {
                    user.Email = trimmedEmail;
                    user.EmailConfirmed = false;
                }

                user.Address = vm.Address;
                string? newImage = null;

                try
                {
                    if (vm.ProfileImage != null && vm.ProfileImage.Length > 0)
                    {
                        newImage = await fileStorage.SaveImageAsync(vm.ProfileImage, "members");
                        user.ProfileImage = newImage;
                    }

                    var updateResult = await userManager.UpdateAsync(user);
                    if (!updateResult.Succeeded)
                    {
                        fileStorage.DeleteImage(newImage, "members");
                        foreach (var e in updateResult.Errors) ModelState.AddModelError("", e.Description);
                        vm.CurrentProfileImage = oldImage;
                        return View("Profile", vm);
                    }

                    if (usernameChanged || emailChanged)
                    {
                        await userManager.UpdateSecurityStampAsync(user);
                    }

                    if (newImage != null && !string.IsNullOrEmpty(oldImage))
                    {
                        fileStorage.DeleteImage(oldImage, "members");
                    }

                    await signInManager.RefreshSignInAsync(user);
                    TempData["Success"] = "Profile updated successfully.";
                    return RedirectToAction(nameof(Profile));
                }
                catch (InvalidOperationException ex)
                {
                    fileStorage.DeleteImage(newImage, "members");
                    ModelState.AddModelError("", ex.Message);
                }
                catch (Exception ex)
                {
                    fileStorage.DeleteImage(newImage, "members");
                    logger.LogError(ex, "Failed to update profile for user {UserId}.", user.Id);
                    ModelState.AddModelError("", "An error occurred while updating your profile. Please try again.");
                }
            }

            vm.CurrentProfileImage = oldImage;
            return View("Profile", vm);
        }
    }
}
