using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockApp.Api.Querying;
using StockApp.Data;
using StockApp.Data.Entities;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;

namespace StockApp.Api.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/employees")]
    public class EmployeesController(AppDbContext db, IPasswordHasher<UserAuth> hasher) : ControllerBase
    {
        // Role allowed to add, change and deactivate employees (name of the built-in role on the Role page).
        private const string EditRole = "Administrator";

        // Code of the parameter that holds the initial password of new accounts.
        private const string DefaultPasswordCode = "PASS";

        private const string AdministratorRole = "Administrator";

        private static readonly Dictionary<string, FilterField<Employee>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["nik"] = FilterFields.Text<Employee>(x => x.Nik),
                ["name"] = FilterFields.Text<Employee>(x => x.Name),
                ["email"] = FilterFields.Text<Employee>(x => x.Email),
                ["position"] = FilterFields.Text<Employee>(x => x.Position),
                ["warehouse"] = FilterFields.Text<Employee>(x => x.Warehouse!.Name),
                ["role"] = FilterFields.Text<Employee>(x => x.RoleUser!.Role.Name),
                ["isActive"] = FilterFields.Bool<Employee>(x => x.IsActive),
            };

        private Expression<Func<Employee, EmployeeDto>> ToDto => e => new EmployeeDto
        {
            Id = e.Id,
            Nik = e.Nik,
            Name = e.Name,
            Email = e.Email,
            Position = e.Position,
            WarehouseId = e.WarehouseId,
            WarehouseName = e.Warehouse != null ? e.Warehouse.Name : null,
            RoleId = e.RoleUser != null ? e.RoleUser.RoleId : (int?)null,
            RoleName = e.RoleUser != null ? e.RoleUser.Role.Name : null,
            IsActive = e.IsActive,
            HasAccount = db.UserAuths.Any(u => u.EmployeeId == e.Id),
            UserName = db.UserAuths.Where(u => u.EmployeeId == e.Id).Select(u => u.UserName).FirstOrDefault(),
        };

        /// <summary>List with per-column filters and paging, processed in SQL.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<EmployeeDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<Employee> query = db.Employees.AsNoTracking();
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
                .OrderBy(e => e.Nik)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(ToDto)
                .ToListAsync();

            return new PagedResult<EmployeeDto> { Items = items, TotalCount = total };
        }

        [HttpGet("get-by-id/{id:int}")]
        public async Task<ActionResult<EmployeeDto>> GetById(int id)
        {
            var dto = await db.Employees.AsNoTracking()
                .Where(e => e.Id == id)
                .Select(ToDto)
                .FirstOrDefaultAsync();

            if (dto is null) return NotFound();
            return dto;
        }

        [HttpPost("create")]
        [Authorize(Roles = EditRole)]
        public async Task<ActionResult<EmployeeDto>> Create(EmployeeDto dto)
        {
            var error = await ValidateAsync(dto, isNew: true);
            if (error is not null) return BadRequest(new { message = error });

            var nik = dto.Nik.Trim();
            if (await db.Employees.AnyAsync(e => e.Nik == nik))
                return Conflict(new { message = $"NIK {nik} is already in use." });

            var employee = new Employee
            {
                Nik = nik,
                Name = dto.Name.Trim(),
                Email = (dto.Email ?? "").Trim(),
                Position = (dto.Position ?? "").Trim(),
                WarehouseId = dto.WarehouseId,
                IsActive = true,
            };
            if (dto.RoleId is int newRoleId)
                employee.RoleUser = new RoleUser { RoleId = newRoleId, IsActive = true };
            db.Employees.Add(employee);

            if (dto.CreateAccount)
            {
                var accountError = await AddAccountAsync(employee);
                if (accountError is not null) return accountError is ObjectResult r ? new ObjectResult(r.Value) { StatusCode = r.StatusCode } : StatusCode(500);
            }

            // Employee, account and role are saved together: all succeed or none.
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Data could not be saved. Make sure the NIK and username are not already in use." });
            }

            var saved = await db.Employees.AsNoTracking().Where(e => e.Id == employee.Id).Select(ToDto).FirstAsync();
            return CreatedAtAction(nameof(GetById), new { id = employee.Id }, saved);
        }

        [HttpPut("update/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int id, EmployeeDto dto)
        {
            var employee = await db.Employees.Include(e => e.RoleUser).ThenInclude(r => r!.Role).FirstOrDefaultAsync(e => e.Id == id);
            if (employee is null) return NotFound();

            var error = await ValidateAsync(dto, isNew: false);
            if (error is not null) return BadRequest(new { message = error });

            if (employee.IsActive && !dto.IsActive && await IsSelfAsync(id))
                return BadRequest(new { message = "You cannot deactivate the employee you are signed in as." });

            // The NIK is not changed (it is the username).
            employee.Name = dto.Name.Trim();
            employee.Email = (dto.Email ?? "").Trim();
            employee.Position = (dto.Position ?? "").Trim();
            employee.WarehouseId = dto.WarehouseId;
            employee.IsActive = dto.IsActive;

            var roleError = await ApplyRoleAsync(employee, dto.RoleId);
            if (roleError is not null) return BadRequest(new { message = roleError });

            // An existing employee without an account can also get one here.
            if (dto.CreateAccount && !await db.UserAuths.AnyAsync(u => u.EmployeeId == id))
            {
                var accountError = await AddAccountAsync(employee);
                if (accountError is not null) return accountError;
            }

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Data could not be saved. Make sure the username is not already in use." });
            }

            return NoContent();
        }

        /// <summary>Deactivated, not deleted. An inactive employee cannot sign in.</summary>
        [HttpDelete("delete/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Delete(int id)
        {
            var employee = await db.Employees.FirstOrDefaultAsync(e => e.Id == id);
            if (employee is null) return NotFound();

            if (await IsSelfAsync(id))
                return BadRequest(new { message = "You cannot deactivate the employee you are signed in as." });

            if (await IsLastAdministratorAsync(id))
                return BadRequest(new { message = "At least one active Administrator is required." });

            employee.IsActive = false;
            await db.SaveChangesAsync();
            return NoContent();
        }

        // ---------------- helper ----------------

        private async Task<string?> ValidateAsync(EmployeeDto dto, bool isNew)
        {
            if (isNew)
            {
                var nik = (dto.Nik ?? "").Trim();
                if (nik.Length == 0) return "NIK is required.";
                if (nik.Length > 30) return "NIK is too long (maximum 30 characters).";
                if (nik.Any(char.IsWhiteSpace)) return "NIK cannot contain spaces.";
            }

            if (string.IsNullOrWhiteSpace(dto.Name)) return "Name is required.";
            if (dto.Name.Trim().Length > 150) return "Name is too long (maximum 150 characters).";

            var email = (dto.Email ?? "").Trim();
            if (email.Length > 150) return "Email is too long (maximum 150 characters).";
            if (email.Length > 0 && !new EmailAddressAttribute().IsValid(email)) return "Email format is not valid.";

            if ((dto.Position ?? "").Trim().Length > 100) return "Position is too long (maximum 100 characters).";

            if (dto.WarehouseId is int wid && !await db.Warehouses.AnyAsync(w => w.Id == wid))
                return "Warehouse not found.";

            if (dto.RoleId is int rid && !await db.Roles.AnyAsync(r => r.Id == rid && r.IsActive))
                return "Role not found or inactive.";

            return null;
        }

        /// <summary>Sets, changes or clears the role of the employee (not saved yet). Returns an error, or null.</summary>
        private async Task<string?> ApplyRoleAsync(Employee employee, int? roleId)
        {
            var current = employee.RoleUser;
            if (current?.RoleId == roleId) return null;

            // Taking the Administrator role away from the last active administrator is not allowed.
            if (current?.Role.Name == AdministratorRole && await IsLastAdministratorAsync(employee.Id))
                return "At least one active Administrator is required.";

            if (roleId is null)
            {
                if (current is not null) db.RoleUsers.Remove(current);
            }
            else if (current is null)
            {
                employee.RoleUser = new RoleUser { RoleId = roleId.Value, IsActive = true };
            }
            else
            {
                current.RoleId = roleId.Value;
                current.UpdatedAt = DateTime.UtcNow;
            }
            return null;
        }

        /// <summary>True when this employee is the only active administrator.</summary>
        private async Task<bool> IsLastAdministratorAsync(int employeeId)
        {
            var isAdmin = await db.RoleUsers.AnyAsync(r => r.EmployeeId == employeeId && r.Role.Name == AdministratorRole);
            if (!isAdmin) return false;
            return !await db.RoleUsers.AnyAsync(r =>
                r.Role.Name == AdministratorRole && r.Employee.IsActive && r.EmployeeId != employeeId);
        }

        /// <summary>Prepares the login account (not saved yet). Returns an error result, or null when ready.</summary>
        private async Task<IActionResult?> AddAccountAsync(Employee employee)
        {
            var userName = employee.Nik;
            if (await db.UserAuths.AnyAsync(u => u.UserName == userName))
                return Conflict(new { message = $"Username {userName} is already used by another account." });

            var password = await db.AppParameterValues
                .Where(v => v.IsActive && v.Parameter.IsActive && v.Parameter.Code == DefaultPasswordCode)
                .OrderBy(v => v.SortOrder).ThenBy(v => v.Id)
                .Select(v => v.Value)
                .FirstOrDefaultAsync();

            if (string.IsNullOrEmpty(password))
                return BadRequest(new { message = $"Parameter {DefaultPasswordCode} (initial password) is empty, so the account cannot be created." });

            var account = new UserAuth
            {
                Employee = employee,
                UserName = userName,
                MustChangePassword = true,
            };
            account.PasswordHash = hasher.HashPassword(account, password);
            db.UserAuths.Add(account);
            return null;
        }

        /// <summary>Is this employee the account that is signed in right now?</summary>
        private async Task<bool> IsSelfAsync(int employeeId)
        {
            if (!int.TryParse(User.FindFirst("sub")?.Value, out var userId)) return false;
            return await db.UserAuths.AnyAsync(u => u.Id == userId && u.EmployeeId == employeeId);
        }
    }
}