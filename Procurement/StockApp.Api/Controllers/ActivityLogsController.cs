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
    /// <summary>Read-only. Log rows cannot be added, changed or deleted from the application.</summary>
    [ApiController]
    [Authorize(Roles = "Administrator")]
    [SkipActivityLog]
    [Route("api/activity-logs")]
    public class ActivityLogsController(AppDbContext db) : ControllerBase
    {
        private static readonly Dictionary<string, FilterField<ActivityLog>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["createdAt"] = FilterFields.Date<ActivityLog>(x => x.CreatedAt),
                ["userName"] = FilterFields.Text<ActivityLog>(x => x.UserName),
                ["action"] = FilterFields.Text<ActivityLog>(x => x.Action),
                ["entityName"] = FilterFields.Text<ActivityLog>(x => x.EntityName),
                ["entityId"] = FilterFields.Text<ActivityLog>(x => x.EntityId),
                ["summary"] = FilterFields.Text<ActivityLog>(x => x.Summary),
                ["ipAddress"] = FilterFields.Text<ActivityLog>(x => x.IpAddress),
            };

        /// <summary>List without the JSON values (they can be large). Newest first.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<ActivityLogDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<ActivityLog> query = db.ActivityLogs.AsNoTracking();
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
                .Select(x => new ActivityLogDto
                {
                    Id = x.Id,
                    CreatedAt = x.CreatedAt,
                    UserId = x.UserId,
                    UserName = x.UserName,
                    Action = x.Action,
                    EntityName = x.EntityName,
                    EntityId = x.EntityId,
                    Summary = x.Summary,
                    IpAddress = x.IpAddress,
                })
                .ToListAsync();

            return new PagedResult<ActivityLogDto> { Items = items, TotalCount = total };
        }

        /// <summary>One row with the JSON before and after.</summary>
        [HttpGet("get-by-id/{id:long}")]
        public async Task<ActionResult<ActivityLogDto>> GetById(long id)
        {
            var dto = await db.ActivityLogs.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new ActivityLogDto
                {
                    Id = x.Id,
                    CreatedAt = x.CreatedAt,
                    UserId = x.UserId,
                    UserName = x.UserName,
                    Action = x.Action,
                    EntityName = x.EntityName,
                    EntityId = x.EntityId,
                    Summary = x.Summary,
                    IpAddress = x.IpAddress,
                    OldValues = x.OldValues,
                    NewValues = x.NewValues,
                })
                .FirstOrDefaultAsync();

            if (dto is null) return NotFound();
            return dto;
        }
    }
}