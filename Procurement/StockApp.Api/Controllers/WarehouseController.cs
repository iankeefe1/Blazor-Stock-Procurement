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
    [Route("api/warehouses")]
    public class WarehousesController(AppDbContext db) : ControllerBase
    {
        // Roles allowed to create, update and deactivate warehouses.
        private const string EditRole = "Administrator";

        // Columns that can be filtered from the page (key = Field in FilterCriterion).
        private static readonly Dictionary<string, FilterField<Warehouse>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["code"] = FilterFields.Text<Warehouse>(w => w.Code),
                ["name"] = FilterFields.Text<Warehouse>(w => w.Name),
                ["address"] = FilterFields.Text<Warehouse>(w => w.Address),
                ["isActive"] = FilterFields.Bool<Warehouse>(w => w.IsActive),
            };

        #region api endpoints
        /// <summary>All warehouses without filters (for dropdowns on other pages).</summary>
        [HttpGet("get-all")]
        public async Task<List<WarehouseDto>> GetAll() =>
            await db.Warehouses
                .AsNoTracking()
                .OrderBy(w => w.Code)
                .Select(w => new WarehouseDto
                {
                    Id = w.Id,
                    Code = w.Code,
                    Name = w.Name,
                    Address = w.Address,
                    IsActive = w.IsActive,
                })
                .ToListAsync();

        /// <summary>Warehouse list with per-column filters and paging, processed in SQL.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<WarehouseDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<Warehouse> query = db.Warehouses.AsNoTracking();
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
                .OrderBy(w => w.Code).ThenBy(w => w.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(w => new WarehouseDto
                {
                    Id = w.Id,
                    Code = w.Code,
                    Name = w.Name,
                    Address = w.Address,
                    IsActive = w.IsActive,
                })
                .ToListAsync();

            return new PagedResult<WarehouseDto> { Items = items, TotalCount = total };
        }

        [HttpGet("get-by-id/{id:int}")]
        public async Task<ActionResult<WarehouseDto>> GetById(int id)
        {
            var w = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (w is null) return NotFound();
            return ToDto(w);
        }

        [HttpPost("create")]
        [Authorize(Roles = EditRole)]
        public async Task<ActionResult<WarehouseDto>> Create(WarehouseDto dto)
        {
            var error = Validate(dto);
            if (error is not null) return BadRequest(new { message = error });

            var code = dto.Code.Trim();
            if (await db.Warehouses.AnyAsync(x => x.Code == code))
                return Conflict(new { message = $"Code {code} is already in use." });

            var now = DateTime.UtcNow;
            var w = new Warehouse
            {
                Code = code,
                Name = dto.Name.Trim(),
                Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim(),
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
            };

            db.Warehouses.Add(w);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Warehouse could not be saved. Make sure the code is not already in use." });
            }

            return CreatedAtAction(nameof(GetById), new { id = w.Id }, ToDto(w));
        }

        [HttpPut("update/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int id, WarehouseDto dto)
        {
            var w = await db.Warehouses.FirstOrDefaultAsync(x => x.Id == id);
            if (w is null) return NotFound();

            var error = Validate(dto);
            if (error is not null) return BadRequest(new { message = error });

            var code = dto.Code.Trim();
            if (await db.Warehouses.AnyAsync(x => x.Code == code && x.Id != id))
                return Conflict(new { message = $"Code {code} is already in use." });

            w.Code = code;
            w.Name = dto.Name.Trim();
            w.Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim();
            w.IsActive = dto.IsActive;
            w.UpdatedAt = DateTime.UtcNow;

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Warehouse could not be saved. Make sure the code is not already in use." });
            }

            return NoContent();
        }

        /// <summary>Deactivated, not deleted.</summary>
        [HttpDelete("delete/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Delete(int id)
        {
            var w = await db.Warehouses.FirstOrDefaultAsync(x => x.Id == id);
            if (w is null) return NotFound();

            w.IsActive = false;
            w.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
            return NoContent();
        }

#endregion

        #region helpers
        // ---------------- helpers ----------------

        private static string? Validate(WarehouseDto dto)
        {
            var code = (dto.Code ?? "").Trim();
            if (code.Length == 0) return "Code is required.";
            if (code.Length > 20) return "Code is too long (maximum 20 characters).";
            if (string.IsNullOrWhiteSpace(dto.Name)) return "Name is required.";
            if (dto.Name.Trim().Length > 100) return "Name is too long (maximum 100 characters).";
            if (dto.Address is { Length: > 300 }) return "Address is too long (maximum 300 characters).";
            return null;
        }

        private static WarehouseDto ToDto(Warehouse w) => new()
        {
            Id = w.Id,
            Code = w.Code,
            Name = w.Name,
            Address = w.Address,
            IsActive = w.IsActive,
        };

        #endregion
    }
}