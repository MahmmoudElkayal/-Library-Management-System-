using System.Text;
using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace LibraryManagementSystem.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<LibraryMember> userManager;
        private readonly SignInManager<LibraryMember> signInManager;
        private readonly IFileStorageService fileStorage;
        private readonly INotificationService notificationService;
        private readonly ILogger<AccountController> logger;

        public AccountController(
            UserManager<LibraryMember> userManager,
            SignInManager<LibraryMember> signInManager,
            IFileStorageService fileStorage,
            INotificationService notificationService,
            ILogger<AccountController> logger)
        {
            this.userManager = userManager;
            this.signInManager = signInManager;
            this.fileStorage = fileStorage;
            this.notificationService = notificationService;
            this.logger = logger;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AuthPolicy")]
        public async Task<IActionResult> Login(LoginViewModel vm)
        {
            if (ModelState.IsValid)
            {
                var identifier = (vm.Identifier ?? "").Trim();
                LibraryMember? user = await userManager.FindByNameAsync(identifier);
                if (user == null && identifier.Contains('@'))
                {
                    user = await userManager.FindByEmailAsync(identifier);
                }

                if (user != null)
                {
                    var result = await signInManager.PasswordSignInAsync(
                        user, vm.Password, vm.RememberMe, lockoutOnFailure: true);

                    if (result.Succeeded)
                    {
                        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
                        {
                            return Redirect(vm.ReturnUrl);
                        }

                        if (await userManager.IsInRoleAsync(user, "Admin"))
                        {
                            return RedirectToAction("Dashboard", "Home");
                        }

                        return RedirectToAction("Index", "Home");
                    }

                    if (result.IsLockedOut)
                    {
                        logger.LogWarning("Locked out user {UserName} attempted to log in.", user.UserName);
                        ModelState.AddModelError("", "Your account is temporarily locked due to multiple failed login attempts. Please try again later.");
                        return View(vm);
                    }
                }

                ModelState.AddModelError("", "Invalid username/password.");
            }

            return View(vm);
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View(new RegisterUserViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AuthPolicy")]
        public async Task<IActionResult> Register(RegisterUserViewModel vm)
        {
            if (ModelState.IsValid)
            {
                string? savedImage = null;
                try
                {
                    var appUser = new LibraryMember
                    {
                        UserName = vm.UserName,
                        Email = vm.Email,
                        Address = vm.Address
                    };

                    if (vm.ProfileImage != null && vm.ProfileImage.Length > 0)
                    {
                        savedImage = await fileStorage.SaveImageAsync(vm.ProfileImage, "members");
                        appUser.ProfileImage = savedImage;
                    }

                    IdentityResult result = await userManager.CreateAsync(appUser, vm.Password);
                    if (result.Succeeded)
                    {
                        var roleResult = await userManager.AddToRoleAsync(appUser, "Member");
                        if (!roleResult.Succeeded)
                        {
                            logger.LogError(
                                "Failed to assign the Member role to {UserName}: {Errors}",
                                vm.UserName,
                                string.Join("; ", roleResult.Errors.Select(e => e.Description)));

                            await userManager.DeleteAsync(appUser);
                            fileStorage.DeleteImage(savedImage, "members");

                            ModelState.AddModelError("", "An error occurred while creating your account. Please try again.");
                            return View("Register", vm);
                        }

                        await signInManager.SignInAsync(appUser, isPersistent: false);
                        return RedirectToAction("Index", "Home");
                    }

                    fileStorage.DeleteImage(savedImage, "members");
                    foreach (var error in result.Errors)
                    {
                        ModelState.AddModelError("", error.Description);
                    }
                }
                catch (InvalidOperationException ex)
                {
                    fileStorage.DeleteImage(savedImage, "members");
                    ModelState.AddModelError("", ex.Message);
                }
                catch (Exception ex)
                {
                    fileStorage.DeleteImage(savedImage, "members");
                    logger.LogError(ex, "An unexpected error occurred during user registration for {UserName}.", vm.UserName);
                    ModelState.AddModelError("", "An error occurred while creating your account. Please try again.");
                }
            }

            return View("Register", vm);
        }

        [HttpGet]
        public IActionResult ForgotPassword() => View("ForgotPassword", new ForgotPasswordViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AuthPolicy")]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel vm)
        {
            if (!ModelState.IsValid) return View("ForgotPassword", vm);

            var user = await userManager.FindByEmailAsync(vm.Email.Trim());
            if (user != null)
            {
                var token = await userManager.GeneratePasswordResetTokenAsync(user);
                var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
                var resetUrl = Url.Action(
                    nameof(ResetPassword),
                    "Account",
                    new { email = user.Email, token = encodedToken },
                    Request.Scheme);

                if (!string.IsNullOrEmpty(user.Email) && !string.IsNullOrEmpty(resetUrl))
                {
                    await notificationService.SendPasswordResetLinkAsync(user.Email, resetUrl);
                }
            }

            return RedirectToAction(nameof(ForgotPasswordConfirmation));
        }

        [HttpGet]
        public IActionResult ForgotPasswordConfirmation() => View("ForgotPasswordConfirmation");

        [HttpGet]
        public IActionResult ResetPassword(string? email, string? token)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
            {
                TempData["Error"] = "Invalid password reset link.";
                return RedirectToAction(nameof(Login));
            }

            return View("ResetPassword", new ResetPasswordViewModel { Email = email, Token = token });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("AuthPolicy")]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel vm)
        {
            if (!ModelState.IsValid) return View("ResetPassword", vm);

            string decodedToken;
            try
            {
                decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(vm.Token));
            }
            catch (FormatException)
            {
                ModelState.AddModelError("", "Invalid or expired password reset request.");
                return View("ResetPassword", vm);
            }

            var user = await userManager.FindByEmailAsync(vm.Email.Trim());
            if (user == null)
            {
                ModelState.AddModelError("", "Invalid or expired password reset request.");
                return View("ResetPassword", vm);
            }

            var result = await userManager.ResetPasswordAsync(user, decodedToken, vm.NewPassword);
            if (result.Succeeded)
            {
                var unlockResult = await userManager.SetLockoutEndDateAsync(user, null);
                if (!unlockResult.Succeeded)
                {
                    logger.LogWarning("Password reset succeeded for {Email}, but failed to clear lockout end date.", user.Email);
                }

                var resetCountResult = await userManager.ResetAccessFailedCountAsync(user);
                if (!resetCountResult.Succeeded)
                {
                    logger.LogWarning("Password reset succeeded for {Email}, but failed to reset access failed count.", user.Email);
                }

                return RedirectToAction(nameof(ResetPasswordConfirmation));
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            return View("ResetPassword", vm);
        }

        [HttpGet]
        public IActionResult ResetPasswordConfirmation() => View("ResetPasswordConfirmation");

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View("AccessDenied");
        }
    }
}
