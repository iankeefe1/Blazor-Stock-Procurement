using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockApp.Data;
using StockApp.Data.Entities;
using StockApp.Shared.Dtos;

namespace StockApp.Api.Controllers
{
    /// <summary>Which menus a role can access, and which menus the signed-in user can access.</summary>
    [ApiController]
    [Authorize]
    [Route("api/role-menus")]
    public class RoleMenusController(AppDbContext db) : ControllerBase
    {
        private const string EditRole = "Administrator";
        private const string AdministratorRole = "Administrator";

        [HttpGet("get-by-role/{roleId:int}")]
        public async Task<ActionResult<RoleMenuDto>> GetByRole(int roleId)
        {
            var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roleId);
            if (role is null) return NotFound();

            var isAdmin = role.Name == AdministratorRole;
            var menuIds = isAdmin
                ? await db.Menus.Where(m => m.IsActive && m.IsMenu).Select(m => m.Id).ToListAsync()
                : await db.RoleMenus.Where(x => x.RoleId == roleId).Select(x => x.MenuId).ToListAsync();

            return new RoleMenuDto { RoleId = role.Id, RoleName = role.Name, IsAdministrator = isAdmin, MenuIds = menuIds };
        }

        /// <summary>Replaces the menus of the role with the given list.</summary>
        [HttpPut("update/{roleId:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int roleId, RoleMenuDto dto)
        {
            var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == roleId);
            if (role is null) return NotFound();

            if (role.Name == AdministratorRole)
                return BadRequest(new { message = "The Administrator role always has access to everything." });

            var wanted = dto.MenuIds.Distinct().ToList();
            var valid = await db.Menus.Where(m => m.IsActive && m.IsMenu && wanted.Contains(m.Id)).Select(m => m.Id).ToListAsync();
            if (valid.Count != wanted.Count)
                return BadRequest(new { message = "One or more menus were not found." });

            var current = await db.RoleMenus.Where(x => x.RoleId == roleId).ToListAsync();
            db.RoleMenus.RemoveRange(current.Where(x => !wanted.Contains(x.MenuId)));

            var existing = current.Select(x => x.MenuId).ToHashSet();
            db.RoleMenus.AddRange(wanted.Where(id => !existing.Contains(id)).Select(id => new RoleMenu { RoleId = roleId, MenuId = id }));

            await db.SaveChangesAsync();
            return NoContent();
        }

        /// <summary>The menus (IsMenu = true) that the signed-in user may open. Read from the database on every call,
        /// so a change on the Role Menu page applies without signing in again.</summary>
        [HttpGet("my-menus")]
        public async Task<ActionResult<List<MenuDto>>> MyMenus()
        {
            if (!int.TryParse(User.FindFirst("sub")?.Value, out var userId)) return Unauthorized();

            var role = await db.UserAuths
                .Where(u => u.Id == userId)
                .Select(u => new
                {
                    RoleId = (int?)u.Employee.RoleUser!.RoleId,
                    Name = u.Employee.RoleUser!.Role.Name,
                    Active = (bool?)u.Employee.RoleUser!.Role.IsActive,
                })
                .FirstOrDefaultAsync();

            IQueryable<Menu> menus = db.Menus.AsNoTracking().Where(m => m.IsActive && m.IsMenu);
            if (role?.RoleId is null || role.Active != true) menus = menus.Where(_ => false);
            else if (role.Name != AdministratorRole)
            {
                var roleId = role.RoleId.Value;
                menus = menus.Where(m => db.RoleMenus.Any(x => x.RoleId == roleId && x.MenuId == m.Id));
            }

            return await menus
                .OrderBy(m => m.SortOrder).ThenBy(m => m.Id)
                .Select(m => new MenuDto
                {
                    Id = m.Id,
                    Path = m.Path,
                    Title = m.Title,
                    Description = m.Description,
                    Icon = m.Icon,
                    GroupName = m.GroupName,
                    SortOrder = m.SortOrder,
                    IsMenu = m.IsMenu,
                })
                .ToListAsync();
        }
    }
}