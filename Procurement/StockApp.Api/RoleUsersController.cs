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
    /// <summary>Which employees have a role. An employee has at most one role.</summary>
    [ApiController]
    [Authorize]
    [Route("api/role-users")]
    public class RoleUsersController(AppDbContext db) : ControllerBase
    {
        private const string EditRole = "Administrator";
        private const string AdministratorRole = "Administrator";

        private static readonly Dictionary<string, FilterField<RoleUser>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["nik"] = FilterFields.Text<RoleUser>(x => x.Employee.Nik),
                ["name"] = FilterFields.Text<RoleUser>(x => x.Employee.Name),
                ["position"] = FilterFields.Text<RoleUser>(x => x.Employee.Position),
            };

        /// <summary>Users of one role, with per-column filters and paging.</summary>
        [HttpPost("search/{roleId:int}")]
        public async Task<ActionResult<PagedResult<RoleUserDto>>> Search(int roleId, PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<RoleUser> query = db.RoleUsers.AsNoTracking().Where(x => x.RoleId == roleId);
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
                .OrderBy(x => x.Employee.Name).ThenBy(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new RoleUserDto
                {
                    Id = x.Id,
                    RoleId = x.RoleId,
                    RoleName = x.Role.Name,
                    EmployeeId = x.EmployeeId,
                    Nik = x.Employee.Nik,
                    Name = x.Employee.Name,
                    Position = x.Employee.Position,
                })
                .ToListAsync();

            return new PagedResult<RoleUserDto> { Items = items, TotalCount = total };
        }

        /// <summary>Active employees that are not in this role yet. RoleName = the role they have now (empty = none).</summary>
        [HttpGet("get-assignable/{roleId:int}")]
        public async Task<List<RoleUserDto>> GetAssignable(int roleId) =>
            await db.Employees.AsNoTracking()
                .Where(e => e.IsActive && (e.RoleUser == null || e.RoleUser.RoleId != roleId))
                .OrderBy(e => e.Name).ThenBy(e => e.Id)
                .Select(e => new RoleUserDto
                {
                    Id = 0,
                    RoleId = roleId,
                    RoleName = e.RoleUser == null ? null : e.RoleUser.Role.Name,
                    EmployeeId = e.Id,
                    Nik = e.Nik,
                    Name = e.Name,
                    Position = e.Position,
                })
                .ToListAsync();

        /// <summary>Gives the role to the employees. Employees that have another role are moved.</summary>
        [HttpPost("create")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Create(RoleUserCreateDto dto)
        {
            var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == dto.RoleId);
            if (role is null) return NotFound(new { message = "Role not found." });
            if (!role.IsActive) return BadRequest(new { message = "This role is inactive." });

            var ids = dto.EmployeeIds.Distinct().ToList();
            if (ids.Count == 0) return BadRequest(new { message = "Choose at least one user." });

            var employees = await db.Employees
                .Include(e => e.RoleUser).ThenInclude(r => r!.Role)
                .Where(e => ids.Contains(e.Id) && e.IsActive)
                .ToListAsync();
            if (employees.Count != ids.Count)
                return BadRequest(new { message = "One or more users were not found or are inactive." });

            // Moving people out of Administrator must leave at least one administrator.
            var leaving = employees.Count(e => e.RoleUser is { Role.Name: AdministratorRole } && role.Name != AdministratorRole);
            if (leaving > 0 && !await AdministratorRemainsAsync(employees.Select(e => e.Id)))
                return BadRequest(new { message = "At least one active Administrator is required." });

            var now = DateTime.UtcNow;
            foreach (var e in employees)
            {
                if (e.RoleUser is null)
                {
                    db.RoleUsers.Add(new RoleUser { RoleId = role.Id, EmployeeId = e.Id, IsActive = true, CreatedAt = now, UpdatedAt = now });
                }
                else
                {
                    e.RoleUser.RoleId = role.Id;
                    e.RoleUser.UpdatedAt = now;
                }
            }

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Users could not be saved. Please try again." });
            }

            return NoContent();
        }

        /// <summary>Takes the role away from the user (RoleUsers.Id). The user then only sees the dashboard.</summary>
        [HttpDelete("delete/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Delete(int id)
        {
            var entity = await db.RoleUsers.Include(r => r.Role).FirstOrDefaultAsync(r => r.Id == id);
            if (entity is null) return NotFound();

            if (entity.Role.Name == AdministratorRole &&
                !await AdministratorRemainsAsync([entity.EmployeeId]))
                return BadRequest(new { message = "At least one active Administrator is required." });

            db.RoleUsers.Remove(entity);
            await db.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>After removing the given employees from Administrator, is at least one active administrator left?</summary>
        private async Task<bool> AdministratorRemainsAsync(IEnumerable<int> employeeIds)
        {
            var ids = employeeIds.ToList();
            var left = await db.RoleUsers.CountAsync(r =>
                r.Role.Name == AdministratorRole && r.Employee.IsActive && !ids.Contains(r.EmployeeId));
            return left > 0;
        }
    }
}