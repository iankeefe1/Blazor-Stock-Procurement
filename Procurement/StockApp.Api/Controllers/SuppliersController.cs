using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Text.RegularExpressions;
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
    [Route("api/suppliers")]
    public class SuppliersController(AppDbContext db) : ControllerBase
    {
        // Roles allowed to create, update and deactivate suppliers.
        private const string EditRole = "Administrator";

        private static readonly Regex PhonePattern = new(@"^[0-9+()\-\s]+$", RegexOptions.Compiled);

        // Columns that can be filtered from the page (key = Field in FilterCriterion).
        private static readonly Dictionary<string, FilterField<Supplier>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["code"] = FilterFields.Text<Supplier>(x => x.Code),
                ["name"] = FilterFields.Text<Supplier>(x => x.Name),
                ["contactPerson"] = FilterFields.Text<Supplier>(x => x.ContactPerson),
                ["phone"] = FilterFields.Text<Supplier>(x => x.Phone),
                ["email"] = FilterFields.Text<Supplier>(x => x.Email),
                ["address"] = FilterFields.Text<Supplier>(x => x.Address),
                ["isActive"] = FilterFields.Bool<Supplier>(x => x.IsActive),
            };

        private static readonly Expression<Func<Supplier, SupplierDto>> ToDto = e => new SupplierDto
        {
            Id = e.Id,
            Code = e.Code,
            Name = e.Name,
            ContactPerson = e.ContactPerson,
            Phone = e.Phone,
            Email = e.Email,
            Address = e.Address,
            IsActive = e.IsActive,
        };

        #region api endpoints

        /// <summary>All suppliers without filters (for dropdowns on other pages).</summary>
        [HttpGet("get-all")]
        public async Task<List<SupplierDto>> GetAll() =>
            await db.Suppliers
                .AsNoTracking()
                .OrderBy(e => e.Code).ThenBy(e => e.Id)
                .Select(ToDto)
                .ToListAsync();

        /// <summary>List with per-column filters and paging, processed in SQL.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<SupplierDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<Supplier> query = db.Suppliers.AsNoTracking();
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
                .OrderBy(e => e.Code).ThenBy(e => e.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(ToDto)
                .ToListAsync();

            return new PagedResult<SupplierDto> { Items = items, TotalCount = total };
        }

        [HttpGet("get-by-id/{id:int}")]
        public async Task<ActionResult<SupplierDto>> GetById(int id)
        {
            var dto = await db.Suppliers
                .AsNoTracking()
                .Where(e => e.Id == id)
                .Select(ToDto)
                .FirstOrDefaultAsync();

            if (dto is null) return NotFound();
            return dto;
        }

        [HttpPost("create")]
        [Authorize(Roles = EditRole)]
        public async Task<ActionResult<SupplierDto>> Create(SupplierDto dto)
        {
            var error = Validate(dto);
            if (error is not null) return BadRequest(new { message = error });

            var code = dto.Code.Trim();
            if (await db.Suppliers.AnyAsync(x => x.Code == code))
                return Conflict(new { message = $"Code {code} is already in use." });

            var now = DateTime.UtcNow;
            var entity = new Supplier { IsActive = true, CreatedAt = now, UpdatedAt = now };
            Apply(entity, dto);

            db.Suppliers.Add(entity);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Supplier could not be saved. Make sure the code is not already in use." });
            }

            dto.Id = entity.Id;
            dto.IsActive = entity.IsActive;
            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, dto);
        }

        [HttpPut("update/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int id, SupplierDto dto)
        {
            var entity = await db.Suppliers.FirstOrDefaultAsync(e => e.Id == id);
            if (entity is null) return NotFound();

            var error = Validate(dto);
            if (error is not null) return BadRequest(new { message = error });

            var code = dto.Code.Trim();
            if (await db.Suppliers.AnyAsync(x => x.Code == code && x.Id != id))
                return Conflict(new { message = $"Code {code} is already in use." });

            Apply(entity, dto);
            entity.IsActive = dto.IsActive;
            entity.UpdatedAt = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Supplier could not be saved. Make sure the code is not already in use." });
            }

            return NoContent();
        }

        /// <summary>Deactivated, not deleted, so purchase history stays intact.</summary>
        [HttpDelete("delete/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Delete(int id)
        {
            var entity = await db.Suppliers.FirstOrDefaultAsync(e => e.Id == id);
            if (entity is null) return NotFound();

            entity.IsActive = false;
            entity.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return NoContent();
        }

        #endregion

        #region helper
        // ---------------- helpers ----------------

        private static void Apply(Supplier entity, SupplierDto dto)
        {
            entity.Code = dto.Code.Trim();
            entity.Name = dto.Name.Trim();
            entity.ContactPerson = Clean(dto.ContactPerson);
            entity.Phone = Clean(dto.Phone);
            entity.Email = Clean(dto.Email);
            entity.Address = Clean(dto.Address);
        }

        private static string? Clean(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static string? Validate(SupplierDto dto)
        {
            var code = (dto.Code ?? "").Trim();
            if (code.Length == 0) return "Code is required.";
            if (code.Length > 20) return "Code is too long (maximum 20 characters).";
            if (code.Any(char.IsWhiteSpace)) return "Code cannot contain spaces.";

            if (string.IsNullOrWhiteSpace(dto.Name)) return "Name is required.";
            if (dto.Name.Trim().Length > 150) return "Name is too long (maximum 150 characters).";

            if ((dto.ContactPerson ?? "").Trim().Length > 100) return "Contact person is too long (maximum 100 characters).";

            var phone = (dto.Phone ?? "").Trim();
            if (phone.Length > 30) return "Phone is too long (maximum 30 characters).";
            if (phone.Length > 0 && !PhonePattern.IsMatch(phone)) return "Phone can only contain digits, spaces and + - ( ).";

            var email = (dto.Email ?? "").Trim();
            if (email.Length > 150) return "Email is too long (maximum 150 characters).";
            if (email.Length > 0 && !new EmailAddressAttribute().IsValid(email)) return "Email format is not valid.";

            if ((dto.Address ?? "").Trim().Length > 300) return "Address is too long (maximum 300 characters).";
            return null;
        }
        #endregion
    }
}