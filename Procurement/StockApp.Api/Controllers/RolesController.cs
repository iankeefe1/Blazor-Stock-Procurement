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
    [Route("api/roles")]
    public class RolesController(AppDbContext db) : ControllerBase
    {
        private const string EditRole = "Administrator";

        // The Administrator role is built in: it cannot be renamed, deactivated or restricted.
        private const string AdministratorRole = "Administrator";

        private static readonly Dictionary<string, FilterField<Role>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["name"] = FilterFields.Text<Role>(x => x.Name),
                ["description"] = FilterFields.Text<Role>(x => x.Description),
                ["isActive"] = FilterFields.Bool<Role>(x => x.IsActive),
            };

        private static readonly Expression<Func<Role, RoleDto>> ToDto = e => new RoleDto
        {
            Id = e.Id,
            Name = e.Name,
            Description = e.Description,
            IsActive = e.IsActive,
            UserCount = e.Users.Count,
        };

        /// <summary>All roles without filters (for dropdowns on other pages).</summary>
        [HttpGet("get-all")]
        public async Task<List<RoleDto>> GetAll() =>
            await db.Roles.AsNoTracking()
                .OrderBy(e => e.Name).ThenBy(e => e.Id)
                .Select(ToDto)
                .ToListAsync();

        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<RoleDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<Role> query = db.Roles.AsNoTracking();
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

            return new PagedResult<RoleDto> { Items = items, TotalCount = total };
        }

        [HttpGet("get-by-id/{id:int}")]
        public async Task<ActionResult<RoleDto>> GetById(int id)
        {
            var dto = await db.Roles.AsNoTracking()
                .Where(e => e.Id == id)
                .Select(ToDto)
                .FirstOrDefaultAsync();

            if (dto is null) return NotFound();
            return dto;
        }

        [HttpPost("create")]
        [Authorize(Roles = EditRole)]
        public async Task<ActionResult<RoleDto>> Create(RoleDto dto)
        {
            var error = Validate(dto);
            if (error is not null) return BadRequest(new { message = error });

            var name = dto.Name.Trim();
            if (await db.Roles.AnyAsync(x => x.Name == name))
                return Conflict(new { message = $"Role {name} already exists." });

            var now = DateTime.UtcNow;
            var entity = new Role
            {
                Name = name,
                Description = Clean(dto.Description),
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
            };

            db.Roles.Add(entity);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Role could not be saved. Make sure the name is not already in use." });
            }

            dto.Id = entity.Id;
            dto.IsActive = true;
            dto.UserCount = 0;
            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, dto);
        }

        [HttpPut("update/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int id, RoleDto dto)
        {
            var entity = await db.Roles.Include(r => r.Users).FirstOrDefaultAsync(e => e.Id == id);
            if (entity is null) return NotFound();

            var error = Validate(dto);
            if (error is not null) return BadRequest(new { message = error });

            var name = dto.Name.Trim();
            var builtIn = entity.Name == AdministratorRole;

            if (builtIn && name != AdministratorRole)
                return BadRequest(new { message = "The Administrator role cannot be renamed." });
            if (builtIn && !dto.IsActive)
                return BadRequest(new { message = "The Administrator role cannot be deactivated." });
            if (entity.IsActive && !dto.IsActive && entity.Users.Count > 0)
                return BadRequest(new { message = "This role still has users. Move them to another role first (Role User page)." });

            if (await db.Roles.AnyAsync(x => x.Name == name && x.Id != id))
                return Conflict(new { message = $"Role {name} already exists." });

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
                return Conflict(new { message = "Role could not be saved. Make sure the name is not already in use." });
            }

            return NoContent();
        }

        /// <summary>Deactivated, not deleted. A role that still has users cannot be deactivated.</summary>
        [HttpDelete("delete/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Delete(int id)
        {
            var entity = await db.Roles.Include(r => r.Users).FirstOrDefaultAsync(e => e.Id == id);
            if (entity is null) return NotFound();

            if (entity.Name == AdministratorRole)
                return BadRequest(new { message = "The Administrator role cannot be deactivated." });
            if (entity.Users.Count > 0)
                return BadRequest(new { message = "This role still has users. Move them to another role first (Role User page)." });

            entity.IsActive = false;
            entity.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return NoContent();
        }

        // ---------------- helpers ----------------

        private static string? Clean(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static string? Validate(RoleDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return "Name is required.";
            if (dto.Name.Trim().Length > 50) return "Name is too long (maximum 50 characters).";
            if (dto.Name.Contains(',')) return "Name cannot contain a comma.";
            if ((dto.Description ?? "").Trim().Length > 300) return "Description is too long (maximum 300 characters).";
            return null;
        }
    }
}