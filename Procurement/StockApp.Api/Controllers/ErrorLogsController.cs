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
    /// <summary>Read-only. Log rows are written by the email sender and cannot be changed from the application.</summary>
    [ApiController]
    [Authorize(Roles = "Administrator")]
    [SkipActivityLog]
    [Route("api/email-logs")]
    public class EmailLogsController(AppDbContext db) : ControllerBase
    {
        private static readonly Dictionary<string, FilterField<EmailLog>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["createdAt"] = FilterFields.Date<EmailLog>(x => x.CreatedAt),
                ["toAddress"] = FilterFields.Text<EmailLog>(x => x.ToAddress),
                ["subject"] = FilterFields.Text<EmailLog>(x => x.Subject),
                ["purpose"] = FilterFields.Text<EmailLog>(x => x.Purpose),
                ["status"] = FilterFields.Text<EmailLog>(x => x.Status),
                ["errorMessage"] = FilterFields.Text<EmailLog>(x => x.ErrorMessage),
            };

        /// <summary>Newest first.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<EmailLogDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<EmailLog> query = db.EmailLogs.AsNoTracking();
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
                .Select(x => new EmailLogDto
                {
                    Id = x.Id,
                    CreatedAt = x.CreatedAt,
                    ToAddress = x.ToAddress,
                    Subject = x.Subject,
                    Purpose = x.Purpose,
                    Status = x.Status,
                    ErrorMessage = x.ErrorMessage,
                })
                .ToListAsync();

            return new PagedResult<EmailLogDto> { Items = items, TotalCount = total };
        }
    }
}