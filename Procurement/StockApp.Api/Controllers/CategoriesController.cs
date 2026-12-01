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
    [ApiController]
    [Authorize]
    [Route("api/categories")]
    public class CategoriesController(AppDbContext db) : ControllerBase
    {
        // Roles allowed to create, update and deactivate categories.
        private const string EditRole = "Administrator";

        // Columns that can be filtered from the page (key = Field in FilterCriterion).
        private static readonly Dictionary<string, FilterField<Category>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["name"] = FilterFields.Text<Category>(x => x.Name),
                ["description"] = FilterFields.Text<Category>(x => x.Description),
                ["isActive"] = FilterFields.Bool<Category>(x => x.IsActive),
            };

        private static readonly Expression<Func<Category, CategoryDto>> ToDto = e => new CategoryDto
        {
            Id = e.Id,
            Name = e.Name,
            Description = e.Description,
            IsActive = e.IsActive,
        };

        /// <summary>All categories without filters (for dropdowns on other pages).</summary>
        [HttpGet("get-all")]
        public async Task<List<CategoryDto>> GetAll() =>
            await db.Categories
                .AsNoTracking()
                .OrderBy(e => e.Name).ThenBy(e => e.Id)
                .Select(ToDto)
                .ToListAsync();

        /// <summary>List with per-column filters and paging, processed in SQL.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<CategoryDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<Category> query = db.Categories.AsNoTracking();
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
                .OrderBy(e => e.Name).ThenBy(e => e.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(ToDto)
                .ToListAsync();

            return new PagedResult<CategoryDto> { Items = items, TotalCount = total };
        }

        [HttpGet("get-by-id/{id:int}")]
        public async Task<ActionResult<CategoryDto>> GetById(int id)
        {
            var dto = await db.Categories
                .AsNoTracking()
                .Where(e => e.Id == id)
                .Select(ToDto)
                .FirstOrDefaultAsync();

            if (dto is null) return NotFound();
            return dto;
        }

        [HttpPost("create")]
        [Authorize(Roles = EditRole)]
        public async Task<ActionResult<CategoryDto>> Create(CategoryDto dto)
        {
            var error = Validate(dto);
            if (error is not null) return BadRequest(new { message = error });

            var name = dto.Name.Trim();
            if (await db.Categories.AnyAsync(x => x.Name == name))
                return Conflict(new { message = $"Category {name} already exists." });

            var now = DateTime.UtcNow;
            var entity = new Category
            {
                Name = name,
                Description = Clean(dto.Description),
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
            };

            db.Categories.Add(entity);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Category could not be saved. Make sure the name is not already in use." });
            }

            dto.Id = entity.Id;
            dto.IsActive = entity.IsActive;
            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, dto);
        }

        [HttpPut("update/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int id, CategoryDto dto)
        {
            var entity = await db.Categories.FirstOrDefaultAsync(e => e.Id == id);
            if (entity is null) return NotFound();

            var error = Validate(dto);
            if (error is not null) return BadRequest(new { message = error });

            var name = dto.Name.Trim();
            if (await db.Categories.AnyAsync(x => x.Name == name && x.Id != id))
                return Conflict(new { message = $"Category {name} already exists." });

            entity.Name = name;
            entity.Description = Clean(dto.Description);
            entity.IsActive = dto.IsActive;
            entity.UpdatedAt = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Category could not be saved. Make sure the name is not already in use." });
            }

            return NoContent();
        }

        /// <summary>Deactivated, not deleted, so items keep their category.</summary>
        [HttpDelete("delete/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Delete(int id)
        {
            var entity = await db.Categories.FirstOrDefaultAsync(e => e.Id == id);
            if (entity is null) return NotFound();

            entity.IsActive = false;
            entity.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return NoContent();
        }

        // ---------------- helpers ----------------

        private static string? Clean(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static string? Validate(CategoryDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return "Name is required.";
            if (dto.Name.Trim().Length > 100) return "Name is too long (maximum 100 characters).";
            if ((dto.Description ?? "").Trim().Length > 300) return "Description is too long (maximum 300 characters).";
            return null;
        }
    }
}