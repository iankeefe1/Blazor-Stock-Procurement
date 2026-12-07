using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockApp.Api.Auditing;
using StockApp.Api.Querying;
using StockApp.Data;
using StockApp.Data.Entities;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Api.Controllers
{
    /// <summary>Read-only. Login rows are written by AuthController and cannot be changed from the application.</summary>
    [ApiController]
    [Authorize(Roles = "Administrator")]
    [SkipActivityLog]
    [Route("api/login-logs")]
    public class LoginLogsController(AppDbContext db) : ControllerBase
    {
        private static readonly Dictionary<string, FilterField<LoginLog>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["createdAt"] = FilterFields.Date<LoginLog>(x => x.CreatedAt),
                ["userName"] = FilterFields.Text<LoginLog>(x => x.UserName),
                ["success"] = FilterFields.Bool<LoginLog>(x => x.Success),
                ["failReason"] = FilterFields.Text<LoginLog>(x => x.FailReason),
                ["ipAddress"] = FilterFields.Text<LoginLog>(x => x.IpAddress),
                ["userAgent"] = FilterFields.Text<LoginLog>(x => x.UserAgent),
            };

        /// <summary>Newest first.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<LoginLogDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<LoginLog> query = db.LoginLogs.AsNoTracking();
            try
            {
                query = query.ApplyFilters(request.Filters, FilterColumns);
            }
            catch (FilterException ex)
            {
                return BadRequest(new { message = ex.Message });
            }

            var total = await query.CountAsync();

            var items = await query
                .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new LoginLogDto
                {
                    Id = x.Id,
                    CreatedAt = x.CreatedAt,
                    UserName = x.UserName,
                    UserId = x.UserId,
                    Success = x.Success,
                    FailReason = x.FailReason,
                    IpAddress = x.IpAddress,
                    UserAgent = x.UserAgent,
                })
                .ToListAsync();

            return new PagedResult<LoginLogDto> { Items = items, TotalCount = total };
        }
    }
}