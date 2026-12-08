using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StockApp.Api.Auditing;
using StockApp.Api.Services;
using StockApp.Data;
using StockApp.Data.Entities;
using StockApp.Shared.Dtos.Auth;

namespace StockApp.Api.Controllers
{
    /// <summary>Forgot password: sends a one-time link by email, and sets a new password with that link. Public.</summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/auth")]
    public class PasswordResetController(
        AppDbContext db,
        IPasswordHasher<UserAuth> hasher,
        IEmailSender email,
        IOptions<EmailOptions> options,
        IActivityLogger activity,
        ILogger<PasswordResetController> logger) : ControllerBase
    {
        private const string LifetimeCode = "RESETMIN";
        private const int DefaultLifetimeMinutes = 30;
        private const string InvalidLink = "The reset link is invalid or has expired. Request a new one.";

        /// <summary>Always answers the same, so nobody can find out which usernames or emails exist.</summary>
        [HttpPost("forgot-password")]
        public async Task<IActionResult> Forgot(ForgotPasswordRequest request)
        {
            var reply = Ok(new { message = "If the account exists and has an email address, a reset link has been sent." });

            var identifier = request.Identifier?.Trim() ?? "";
            if (identifier.Length is 0 or > 150) return reply;

            var matches = await db.UserAuths.Include(u => u.Employee)
                .Where(u => u.IsActive && u.Employee.IsActive && (u.UserName == identifier || u.Employee.Email == identifier))
                .Take(2)
                .ToListAsync();

            if (matches.Count != 1) return reply;   // none, or an email address shared by two accounts
            var user = matches[0];

            if (string.IsNullOrWhiteSpace(user.Employee.Email))
            {
                logger.LogWarning("Password reset for {UserName} skipped: the employee has no email address.", user.UserName);
                return reply;
            }

            var now = DateTime.UtcNow;
            if (await db.PasswordResetTokens.AnyAsync(t => t.UserAuthId == user.Id && t.CreatedAt > now.AddMinutes(-1)))
                return reply;   // one link per minute at most

            var minutes = await LifetimeMinutesAsync();

            // Older links stop working.
            await db.PasswordResetTokens
                .Where(t => t.UserAuthId == user.Id && t.UsedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now));

            var token = WebEncoders(RandomNumberGenerator.GetBytes(32));
            db.PasswordResetTokens.Add(new PasswordResetToken
            {
                UserAuthId = user.Id,
                TokenHash = Hash(token),
                ExpiresAt = now.AddMinutes(minutes),
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                CreatedAt = now,
            });
            await db.SaveChangesAsync();

            var baseUrl = options.Value.ResetBaseUrl.TrimEnd('/');
            var link = $"{baseUrl}/reset-password?token={token}";

            try
            {
                await email.SendAsync(user.Employee.Email, "Reset your StockApp password", Body(user.Employee.Name, link, minutes), "Password reset");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Password reset email could not be sent.");   // the answer stays the same
            }

            return reply;
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> Reset(ResetPasswordRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Token)) return BadRequest(new { message = InvalidLink });

            var now = DateTime.UtcNow;
            var hash = Hash(request.Token.Trim());
            var row = await db.PasswordResetTokens
                .Include(t => t.UserAuth).ThenInclude(u => u.Employee)
                .FirstOrDefaultAsync(t => t.TokenHash == hash && t.UsedAt == null && t.ExpiresAt > now);

            if (row is null || !row.UserAuth.IsActive || !row.UserAuth.Employee.IsActive)
                return BadRequest(new { message = InvalidLink });

            var problem = CheckPassword(request.NewPassword, row.UserAuth.UserName);
            if (problem is not null) return BadRequest(new { message = problem });

            var user = row.UserAuth;
            user.PasswordHash = hasher.HashPassword(user, request.NewPassword);
            user.MustChangePassword = false;
            user.FailedCount = 0;
            user.LockoutEnd = null;
            row.UsedAt = now;
            await db.SaveChangesAsync();

            // Any other open link of this account stops working too.
            await db.PasswordResetTokens
                .Where(t => t.UserAuthId == user.Id && t.UsedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now));

            await activity.LogAsync("Update", "UserAuth", user.Id.ToString(), $"Password of {user.UserName} was reset with an email link");

            return Ok(new { message = "Your password has been changed. You can sign in now." });
        }

        // ---- helpers ----

        public static string? CheckPassword(string? password, string userName)
        {
            if (string.IsNullOrEmpty(password) || password.Length < 8)
                return "The password must be at least 8 characters.";
            if (password.Length > 100)
                return "The password must be at most 100 characters.";
            if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
                return "The password must contain at least one letter and one number.";
            if (string.Equals(password, userName, StringComparison.OrdinalIgnoreCase))
                return "The password must not be the same as the username.";
            return null;
        }

        private async Task<int> LifetimeMinutesAsync()
        {
            var value = await db.AppParameterValues
                .Where(v => v.IsActive && v.Parameter.IsActive && v.Parameter.Code == LifetimeCode)
                .OrderBy(v => v.SortOrder).ThenBy(v => v.Id)
                .Select(v => v.Value)
                .FirstOrDefaultAsync();

            return int.TryParse(value, out var minutes) && minutes > 0 ? minutes : DefaultLifetimeMinutes;
        }

        private static string WebEncoders(byte[] bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static string Hash(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

        private static string Body(string name, string link, int minutes)
        {
            var safeName = WebUtility.HtmlEncode(name);
            var safeLink = WebUtility.HtmlEncode(link);
            return $"""
                <div style="font-family:Segoe UI,Arial,sans-serif;font-size:14px;color:#18181b;">
                  <p>Hello {safeName},</p>
                  <p>We received a request to reset the password of your StockApp account.
                     Click the button below to choose a new password. The link works once and expires in {minutes} minutes.</p>
                  <p><a href="{safeLink}" style="display:inline-block;padding:10px 18px;background:#18181b;color:#fafafa;
                     text-decoration:none;border-radius:6px;">Change password</a></p>
                  <p>If the button does not work, copy this address into your browser:<br/>{safeLink}</p>
                  <p>If you did not ask for this, you can ignore this email: your password stays the same.</p>
                </div>
                """;
        }
    }
}