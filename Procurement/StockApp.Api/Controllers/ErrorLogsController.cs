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
    [Route("api/error-logs")]
    public class ErrorLogsController(AppDbContext db) : ControllerBase
    {
        private static readonly Dictionary<string, FilterField<ErrorLog>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["createdAt"] = FilterFields.Date<ErrorLog>(x => x.CreatedAt),
                ["source"] = FilterFields.Text<ErrorLog>(x => x.Source),
                ["level"] = FilterFields.Text<ErrorLog>(x => x.Level),
                ["message"] = FilterFields.Text<ErrorLog>(x => x.Message),
                ["exceptionType"] = FilterFields.Text<ErrorLog>(x => x.ExceptionType),
                ["httpMethod"] = FilterFields.Text<ErrorLog>(x => x.HttpMethod),
                ["requestPath"] = FilterFields.Text<ErrorLog>(x => x.RequestPath),
            };

        /// <summary>List without the stack trace (it can be large). Newest first.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<ErrorLogDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<ErrorLog> query = db.ErrorLogs.AsNoTracking();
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
                .Select(x => new ErrorLogDto
                {
                    Id = x.Id,
                    CreatedAt = x.CreatedAt,
                    Source = x.Source,
                    Level = x.Level,
                    Message = x.Message,
                    ExceptionType = x.ExceptionType,
                    RequestPath = x.RequestPath,
                    HttpMethod = x.HttpMethod,
                    StatusCode = x.StatusCode,
                    UserId = x.UserId,
                    TraceId = x.TraceId,
                })
                .ToListAsync();

            return new PagedResult<ErrorLogDto> { Items = items, TotalCount = total };
        }

        /// <summary>One row with the stack trace.</summary>
        [HttpGet("get-by-id/{id:long}")]
        public async Task<ActionResult<ErrorLogDto>> GetById(long id)
        {
            var dto = await db.ErrorLogs.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new ErrorLogDto
                {
                    Id = x.Id,
                    CreatedAt = x.CreatedAt,
                    Source = x.Source,
                    Level = x.Level,
                    Message = x.Message,
                    ExceptionType = x.ExceptionType,
                    RequestPath = x.RequestPath,
                    HttpMethod = x.HttpMethod,
                    StatusCode = x.StatusCode,
                    UserId = x.UserId,
                    TraceId = x.TraceId,
                    StackTrace = x.StackTrace,
                })
                .FirstOrDefaultAsync();

            if (dto is null) return NotFound();
            return dto;
        }
    }

    /// <summary>Errors that happen in the browser (Blazor) are sent here by the web app. Any signed-in user.</summary>
    [ApiController]
    [Authorize]
    [SkipActivityLog]
    [Route("api/client-errors")]
    public class ClientErrorsController(IErrorLogger errors) : ControllerBase
    {
        [HttpPost]
        public async Task<IActionResult> Report(ClientErrorDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Message)) return BadRequest(new { message = "Message is required." });

            var level = dto.Level is "Warning" or "Error" or "Critical" ? dto.Level : "Error";
            await errors.LogAsync(
                "Web", level, dto.Message, dto.ExceptionType, dto.StackTrace, dto.Path,
                userId: User.FindFirst("sub")?.Value, traceId: HttpContext.TraceIdentifier);

            return NoContent();
        }
    }
}