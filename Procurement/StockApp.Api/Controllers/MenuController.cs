using System.Linq.Expressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockApp.Api.Querying;
using StockApp.Data;
using StockApp.Data.Entities;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Api.Controllers
{
    /// <summary>
    /// The pages of the application. Rows come from the SQL script: menus cannot be added, deleted or moved,
    /// and the path cannot be changed. Only the page name (Title) and description can be edited.
    /// </summary>
    [ApiController]
    [Authorize]
    [Route("api/menus")]
    public class MenusController(AppDbContext db) : ControllerBase
    {
        private const string EditRole = "Administrator";

        private static readonly Dictionary<string, FilterField<Menu>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["path"] = FilterFields.Text<Menu>(x => x.Path),
                ["title"] = FilterFields.Text<Menu>(x => x.Title),
                ["description"] = FilterFields.Text<Menu>(x => x.Description),
                ["groupName"] = FilterFields.Text<Menu>(x => x.GroupName),
            };

        private static readonly Expression<Func<Menu, MenuDto>> ToDto = e => new MenuDto
        {
            Id = e.Id,
            Path = e.Path,
            Title = e.Title,
            Description = e.Description,
            Icon = e.Icon,
            GroupName = e.GroupName,
            SortOrder = e.SortOrder,
            IsMenu = e.IsMenu,
        };

        /// <summary>All pages. Read by every signed-in user (page titles and descriptions, sidebar).</summary>
        [HttpGet("get-all")]
        public async Task<List<MenuDto>> GetAll() =>
            await db.Menus.AsNoTracking()
                .Where(e => e.IsActive)
                .OrderBy(e => e.SortOrder).ThenBy(e => e.Id)
                .Select(ToDto)
                .ToListAsync();

        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<MenuDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<Menu> query = db.Menus.AsNoTracking().Where(e => e.IsActive);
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
                .OrderBy(e => e.SortOrder).ThenBy(e => e.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(ToDto)
                .ToListAsync();

            return new PagedResult<MenuDto> { Items = items, TotalCount = total };
        }

        [HttpGet("get-by-id/{id:int}")]
        public async Task<ActionResult<MenuDto>> GetById(int id)
        {
            var dto = await db.Menus.AsNoTracking()
                .Where(e => e.Id == id)
                .Select(ToDto)
                .FirstOrDefaultAsync();

            if (dto is null) return NotFound();
            return dto;
        }

        /// <summary>Only Title and Description are applied. Path and everything else in the body is ignored.</summary>
        [HttpPut("update/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int id, MenuDto dto)
        {
            var entity = await db.Menus.FirstOrDefaultAsync(e => e.Id == id);
            if (entity is null) return NotFound();

            if (string.IsNullOrWhiteSpace(dto.Title)) return BadRequest(new { message = "Page name is required." });
            if (dto.Title.Trim().Length > 100) return BadRequest(new { message = "Page name is too long (maximum 100 characters)." });
            if ((dto.Description ?? "").Trim().Length > 300) return BadRequest(new { message = "Description is too long (maximum 300 characters)." });

            entity.Title = dto.Title.Trim();
            entity.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            entity.UpdatedAt = DateTime.UtcNow;

            await db.SaveChangesAsync();
            return NoContent();
        }
    }
}