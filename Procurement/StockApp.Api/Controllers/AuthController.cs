using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockApp.Api.Services;
using StockApp.Data;
using StockApp.Data.Entities;
using StockApp.Shared.Dtos.Auth;

namespace StockApp.Api.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController(AppDbContext db, TokenService tokens, IPasswordHasher<UserAuth> hasher) : ControllerBase
    {
        private const int MaxFailed = 5;
        private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(15);

        [HttpPost("login")]
        public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
        {
            var userName = request.Username.Trim();
            var user = await db.UserAuths.Include(u => u.Employee)
                .FirstOrDefaultAsync(u => u.UserName == userName);

            string? failReason = null;
            var rehash = false;

            if (user is null) failReason = "Username not found";
            else if (!user.IsActive || !user.Employee.IsActive) failReason = "Account inactive";
            else if (user.LockoutEnd > DateTime.UtcNow) failReason = "Account locked";
            else
            {
                var check = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
                if (check == PasswordVerificationResult.Failed)
                {
                    failReason = "Wrong password";
                    user.FailedCount++;
                    if (user.FailedCount >= MaxFailed)
                    {
                        user.LockoutEnd = DateTime.UtcNow.Add(LockoutTime);
                        user.FailedCount = 0;
                    }
                }
                else rehash = check == PasswordVerificationResult.SuccessRehashNeeded;
            }

            if (failReason is null && user is not null)
            {
                user.FailedCount = 0;
                user.LockoutEnd = null;
                user.LastLoginAt = DateTime.UtcNow;
                if (rehash) user.PasswordHash = hasher.HashPassword(user, request.Password);
            }

            await WriteLogAsync(userName, user?.Id.ToString(), failReason);   // also saves the user changes

            if (failReason is not null)
            {
                // HTTP 200 + Success=false so no red error shows in the browser console.
                return new LoginResponse
                {
                    Success = false,
                    Message = failReason == "Account locked"
                        ? "Account is temporarily locked. Try again in a few minutes."
                        : "Username or password is incorrect.",   // deliberately the same for every cause
                };
            }

            var roles = await RolesOfAsync(user!);
            var (token, expires) = tokens.Create(user!, roles);

            return new LoginResponse
            {
                Success = true,
                Token = token,
                ExpiresAt = expires,
                UserName = user!.UserName,
                FullName = user.Employee.Name,
                Roles = roles,
            };
        }

        [Authorize]
        [HttpGet("me")]
        public async Task<ActionResult<LoginResponse>> Me()
        {
            if (!int.TryParse(User.FindFirst("sub")?.Value, out var id)) return Unauthorized();

            var user = await db.UserAuths.Include(u => u.Employee).FirstOrDefaultAsync(u => u.Id == id);
            if (user is null || !user.IsActive || !user.Employee.IsActive) return Unauthorized();

            return new LoginResponse
            {
                Success = true,
                UserName = user.UserName,
                FullName = user.Employee.Name,
                Roles = await RolesOfAsync(user),
            };
        }

        // The role of the account comes from Role User (RoleUsers): one active role per employee.
        private async Task<string[]> RolesOfAsync(UserAuth user) =>
            await db.RoleUsers
                .Where(r => r.EmployeeId == user.EmployeeId && r.Role.IsActive)
                .Select(r => r.Role.Name)
                .ToArrayAsync();

        private async Task WriteLogAsync(string userName, string? userId, string? failReason)
        {
            var agent = Request.Headers.UserAgent.ToString();

            db.LoginLogs.Add(new LoginLog
            {
                UserName = userName.Length > 256 ? userName[..256] : userName,
                UserId = userId,
                Success = failReason is null,
                FailReason = failReason,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = agent.Length > 512 ? agent[..512] : agent,
            });
            await db.SaveChangesAsync();
        }
    }
}