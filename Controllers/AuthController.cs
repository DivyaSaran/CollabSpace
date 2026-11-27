using System.Security.Claims;
using System.Text;
using CollabSpace.DTOs;
using CollabSpace.Models;
using CollabSpace.Repositories;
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

        private const string LockoutMessage = "Account Locked. Please try login after 5 mins.";

        public AuthController(
            UserManager<User> userManager,
            SignInManager<User> signInManager,
            RoleManager<IdentityRole> roleManager,
            IAuditLogRepository auditRepo)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _auditRepo = auditRepo;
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
                Email = request.Email,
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

            await _auditRepo.LogAsync(
                user.Id,
                user.Email ?? user.UserName ?? "Unknown",
                "User Registered",
                "Authentication",
                $"New account registered with role '{roleToAssign}'.");

            return Ok(new { message = $"User registered successfully as {roleToAssign}." });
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

            await _auditRepo.LogAsync(user.Id, user.Email ?? "Unknown", "Password Reset Requested", "Authentication", "Generated password reset link.");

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
}