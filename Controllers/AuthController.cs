using System.Security.Claims;
using System.Text;
using CollabSpace.DTOs;
using CollabSpace.Models;
using CollabSpace.Repositories;
using CollabSpace.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace CollabSpace.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [IgnoreAntiforgeryToken]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IAuditLogRepository _auditRepo;

        private readonly IEmailService _emailService;

        private const string LockoutMessage = "Account Locked. Please try login after 5 mins.";

        public AuthController(
            UserManager<User> userManager,
            SignInManager<User> signInManager,
            RoleManager<IdentityRole> roleManager,
            IAuditLogRepository auditRepo,
            IEmailService emailService)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _auditRepo = auditRepo;
            _emailService = emailService;
        }

        // POST: /api/Auth/register
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { message = "Email and password are required." });
            }

            var user = new User
            {
                UserName = request.UserName,
                Email = request.Email.Trim(),
                Name = request.Name
            };

            var result = await _userManager.CreateAsync(user, request.Password);

            if (!result.Succeeded)
            {
                var errors = string.Join(" ", result.Errors.Select(e => e.Description));
                return BadRequest(new { message = errors });
            }

            if (!await _roleManager.RoleExistsAsync("Admin"))
            {
                await _roleManager.CreateAsync(new IdentityRole("Admin"));
            }
            if (!await _roleManager.RoleExistsAsync("Member"))
            {
                await _roleManager.CreateAsync(new IdentityRole("Member"));
            }

            var roleToAssign = string.Equals(request.Role, "Admin", StringComparison.OrdinalIgnoreCase)
                ? "Admin"
                : "Member";

            await _userManager.AddToRoleAsync(user, roleToAssign);

            // Generate Email Confirmation Token & Link
            var rawToken = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(rawToken));
            var verifyUrl = $"{Request.Scheme}://{Request.Host}/confirm-email?userId={Uri.EscapeDataString(user.Id)}&token={encodedToken}";

            var htmlBody = $@"
                <div style='font-family: Arial, sans-serif; max-width: 520px; margin: auto; padding: 20px; border: 1px solid #e0e0e0; border-radius: 8px;'>
                    <h2 style='color: #0d6efd;'>Welcome to CollabSpace, {System.Net.WebUtility.HtmlEncode(user.Name)}!</h2>
                    <p>Please verify your email address to activate your account and sign in:</p>
                    <p style='text-align: center; margin: 28px 0;'>
                        <a href='{verifyUrl}' style='background-color: #198754; color: #ffffff; padding: 12px 24px; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                            Verify Email Address
                        </a>
                    </p>
                    <p style='font-size: 12px; color: #6c757d;'>If the button does not work, copy and paste this link into your browser:<br/>{verifyUrl}</p>
                </div>";

            try
            {
                await _emailService.SendEmailAsync(user.Email!, "Verify your CollabSpace account", htmlBody);
            }
            catch (Exception ex)
            {
                await _auditRepo.LogAsync(user.Id, user.Email!, "Verification Email Failed", "Authentication", ex.Message);
                return StatusCode(StatusCodes.Status500InternalServerError, new
                {
                    message = "Account created, but failed to send verification email. Check SMTP settings."
                });
            }

            await _auditRepo.LogAsync(
                user.Id,
                user.Email ?? user.UserName ?? "Unknown",
                "User Registered",
                "Authentication",
                $"New account registered with role '{roleToAssign}'.");

            return Ok(new { message = $"User registered successfully as {roleToAssign}." });
        }

        // POST: /api/Auth/confirm-email
        [HttpPost("confirm-email")]
        [AllowAnonymous]
        public async Task<IActionResult> ConfirmEmail([FromBody] ConfirmEmailDto model)
        {
            if (string.IsNullOrWhiteSpace(model.UserId) || string.IsNullOrWhiteSpace(model.Token))
                return BadRequest(new { message = "Invalid verification link." });

            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user == null)
                return BadRequest(new { message = "User account not found." });

            if (user.EmailConfirmed)
                return Ok(new { message = "Email is already verified. You can sign in now." });

            try
            {
                var decodedBytes = WebEncoders.Base64UrlDecode(model.Token);
                var rawToken = Encoding.UTF8.GetString(decodedBytes);

                var result = await _userManager.ConfirmEmailAsync(user, rawToken);
                if (result.Succeeded)
                {
                    await _auditRepo.LogAsync(user.Id, user.Email ?? "Unknown", "Email Verified", "Authentication", "User confirmed email address.");
                    return Ok(new { message = "Email verified successfully! You can now sign in." });
                }

                var errors = string.Join(" ", result.Errors.Select(e => e.Description));
                return BadRequest(new { message = errors });
            }
            catch
            {
                return BadRequest(new { message = "Invalid or expired verification token." });
            }
        }

        // POST: /api/Auth/login
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                await _auditRepo.LogAsync(null, request.Email, "Failed Login", "Authentication", "Login attempted for non-existent email.");
                return Unauthorized(new { message = "Invalid email or password." });
            }

            var result = await _signInManager.PasswordSignInAsync(
                user.UserName!,
                request.Password,
                isPersistent: request.RememberMe,
                lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                await _auditRepo.LogAsync(user.Id, user.Email ?? "Unknown", "Account Locked", "Authentication", "Account locked out for 5 minutes due to repeated failed attempts.");
                return StatusCode(StatusCodes.Status423Locked, new { message = LockoutMessage });
            }

            if (!result.Succeeded)
            {
                await _auditRepo.LogAsync(user.Id, user.Email ?? "Unknown", "Failed Login", "Authentication", "Invalid password entered.");
                return Unauthorized(new { message = "Invalid email or password." });
            }

            await _auditRepo.LogAsync(user.Id, user.Email ?? "Unknown", "User Login", "Authentication", "Signed in via API.");

            var roles = await _userManager.GetRolesAsync(user);

            return Ok(new
            {
                user.Id,
                user.UserName,
                user.Name,
                user.Email,
                Role = roles.FirstOrDefault() ?? "Member"
            });
        }

        // POST: /api/Auth/form-login
        [HttpPost("form-login")]
        public async Task<IActionResult> FormLogin([FromForm] LoginRequest request)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                await _auditRepo.LogAsync(null, request.Email, "Failed Login", "Authentication", "Login attempted for non-existent email.");
                return Redirect("/login?error=" + Uri.EscapeDataString("Invalid credentials."));
            }
            // Block unverified users with a clear message before checking password
            if (!user.EmailConfirmed)
            {
                return Redirect("/login?error=" + Uri.EscapeDataString("Please verify your email address first. Check your inbox for the verification link."));
            }

            var result = await _signInManager.PasswordSignInAsync(
                user.UserName!,
                request.Password,
                isPersistent: request.RememberMe,
                lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                await _auditRepo.LogAsync(user.Id, user.Email ?? "Unknown", "Account Locked", "Authentication", "Account locked out for 5 minutes due to repeated failed attempts.");
                return Redirect("/login?error=" + Uri.EscapeDataString(LockoutMessage));
            }

            if (!result.Succeeded)
            {
                await _auditRepo.LogAsync(user.Id, user.Email ?? "Unknown", "Failed Login", "Authentication", "Invalid password entered.");
                return Redirect("/login?error=" + Uri.EscapeDataString("Invalid credentials."));
            }

            await _auditRepo.LogAsync(user.Id, user.Email ?? "Unknown", "User Login", "Authentication", "Signed in via web login form.");

            // Redirect to workspaces page with the cookie attached to browser headers
            return Redirect("/workspaces");
        }

        // POST: /api/Auth/logout (API)
        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var email = User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name ?? "Unknown";

            await _signInManager.SignOutAsync();

            if (!string.IsNullOrEmpty(userId))
            {
                await _auditRepo.LogAsync(userId, email, "User Logout", "Authentication", "User signed out.");
            }

            return Ok(new { message = "Logged out successfully." });
        }

        // POST: /api/Auth/form-logout (Browser Form Submit - clears AuthCookie properly)
        [HttpPost("form-logout")]
        public async Task<IActionResult> FormLogout()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var email = User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name ?? "Unknown";

            await _signInManager.SignOutAsync();
            Response.Cookies.Delete("CollabSpace.AuthCookie");

            if (!string.IsNullOrEmpty(userId))
            {
                await _auditRepo.LogAsync(userId, email, "User Logout", "Authentication", "User signed out via navigation menu.");
            }

            return Redirect("/login");
        }

        [HttpPost("forgot-password")]
        [AllowAnonymous]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (user == null)
            {
                return Ok(new { Message = "If an account with that email exists, a password reset link has been generated." });
            }

            var rawToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(rawToken));
            var resetUrl = $"{Request.Scheme}://{Request.Host}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={encodedToken}";

            var htmlBody = $@"
                <div style='font-family: Arial, sans-serif; max-width: 520px; margin: auto; padding: 20px; border: 1px solid #e0e0e0; border-radius: 8px;'>
                    <h2 style='color: #0d6efd;'>CollabSpace Password Reset</h2>
                    <p>We received a request to reset the password for <strong>{System.Net.WebUtility.HtmlEncode(user.Email!)}</strong>.</p>
                    <p style='text-align: center; margin: 28px 0;'>
                        <a href='{resetUrl}' style='background-color: #0d6efd; color: #ffffff; padding: 12px 24px; text-decoration: none; border-radius: 5px; font-weight: bold;'>
                            Reset Password
                        </a>
                    </p>
                    <p style='font-size: 12px; color: #6c757d;'>If you did not request this, you can safely ignore this email.</p>
                </div>";

            await _emailService.SendEmailAsync(user.Email!, "Reset your CollabSpace password", htmlBody);
            await _auditRepo.LogAsync(user.Id, user.Email!, "Password Reset Email Sent", "Authentication", "Sent password reset link via SMTP.");
           
            return Ok(new
            {
                Message = "Password reset link generated.",
                ResetLink = resetUrl
            });
        }

        [HttpPost("reset-password")]
        [AllowAnonymous]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (user == null)
            {
                return BadRequest(new { Message = "Invalid password reset request." });
            }

            try
            {
                var decodedBytes = WebEncoders.Base64UrlDecode(model.Token);
                var rawToken = Encoding.UTF8.GetString(decodedBytes);

                var result = await _userManager.ResetPasswordAsync(user, rawToken, model.NewPassword);
                if (result.Succeeded)
                {
                    await _userManager.ResetAccessFailedCountAsync(user);
                    await _auditRepo.LogAsync(user.Id, user.Email ?? "Unknown", "Password Reset Completed", "Authentication", "User reset password and cleared any active lockout.");
                    return Ok(new { Message = "Your password has been reset successfully. You can now sign in." });
                }

                var errors = string.Join(" ", result.Errors.Select(e => e.Description));
                return BadRequest(new { Message = errors });
            }
            catch
            {
                return BadRequest(new { Message = "Invalid or expired reset token." });
            }
        }


    }

    public class RegisterRequest
    {
        public string UserName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Role { get; set; } = "Member";
    }

    public class LoginRequest
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public bool RememberMe { get; set; }
    }

    public class ConfirmEmailDto
    {
        public string UserId { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
    }
}