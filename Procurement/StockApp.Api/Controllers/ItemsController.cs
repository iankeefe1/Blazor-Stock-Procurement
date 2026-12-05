using System.Linq.Expressions;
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
    [ApiController]
    [Authorize]
    [Route("api/items")]
    public class ItemsController(AppDbContext db, IActivityLogger activity) : ControllerBase
    {
        // Roles allowed to create, update, deactivate and change pictures.
        private const string EditRole = "Administrator";

        private const string UnitParameter = "UNIT";
        private const string FileMaxParameter = "FILEMAX";     // maximum upload size in MB (first active value)
        private const int DefaultMaxMb = 10;
        private const long MaxRequestBytes = 30 * 1024 * 1024; // hard cap for the request itself

        // Columns that can be filtered from the page (key = Field in FilterCriterion).
        private static readonly Dictionary<string, FilterField<Item>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["code"] = FilterFields.Text<Item>(x => x.Code),
                ["name"] = FilterFields.Text<Item>(x => x.Name),
                ["category"] = FilterFields.Text<Item>(x => x.Category.Name),
                ["unit"] = FilterFields.Text<Item>(x => x.Unit),
                ["isActive"] = FilterFields.Bool<Item>(x => x.IsActive),
            };

        // Projection only: the picture bytes are never loaded for lists.
        private static readonly Expression<Func<Item, ItemDto>> ToDto = e => new ItemDto
        {
            Id = e.Id,
            Code = e.Code,
            Name = e.Name,
            CategoryId = e.CategoryId,
            CategoryName = e.Category.Name,
            Unit = e.Unit,
            MinStock = e.MinStock,
            Description = e.Description,
            HasImage = e.ImageData != null,
            ImageFileName = e.ImageFileName,
            IsActive = e.IsActive,
        };

        /// <summary>All products without filters (for dropdowns on other pages).</summary>
        [HttpGet("get-all")]
        public async Task<List<ItemDto>> GetAll() =>
            await db.Items
                .AsNoTracking()
                .OrderBy(e => e.Code).ThenBy(e => e.Id)
                .Select(ToDto)
                .ToListAsync();

        /// <summary>List with per-column filters and paging, processed in SQL.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<ItemDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<Item> query = db.Items.AsNoTracking();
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

            return new PagedResult<ItemDto> { Items = items, TotalCount = total };
        }

        [HttpGet("get-by-id/{id:int}")]
        public async Task<ActionResult<ItemDto>> GetById(int id)
        {
            var dto = await db.Items
                .AsNoTracking()
                .Where(e => e.Id == id)
                .Select(ToDto)
                .FirstOrDefaultAsync();

            if (dto is null) return NotFound();
            return dto;
        }

        [HttpPost("create")]
        [Authorize(Roles = EditRole)]
        public async Task<ActionResult<ItemDto>> Create(ItemDto dto)
        {
            var error = Validate(dto, requireCode: true);
            if (error is not null) return BadRequest(new { message = error });

            var code = dto.Code.Trim();
            if (await db.Items.AnyAsync(x => x.Code == code))
                return Conflict(new { message = $"Code {code} is already in use." });

            error = await CheckReferencesAsync(dto, currentCategoryId: null, currentUnit: null);
            if (error is not null) return BadRequest(new { message = error });

            var now = DateTime.UtcNow;
            var entity = new Item
            {
                Code = code,
                Name = dto.Name.Trim(),
                CategoryId = dto.CategoryId,
                Unit = dto.Unit.Trim(),
                MinStock = dto.MinStock,
                Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
            };

            db.Items.Add(entity);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Product could not be saved. Make sure the code is not already in use." });
            }

            var saved = await db.Items.AsNoTracking().Where(e => e.Id == entity.Id).Select(ToDto).FirstAsync();
            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, saved);
        }

        /// <summary>The code is not changed. Uses ExecuteUpdate so the picture is never loaded.</summary>
        [HttpPut("update/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int id, ItemDto dto)
        {
            var current = await db.Items.AsNoTracking()
                .Where(e => e.Id == id)
                .Select(e => new { e.Name, e.CategoryId, e.Unit, e.MinStock, e.Description, e.IsActive })
                .FirstOrDefaultAsync();
            if (current is null) return NotFound();

            var error = Validate(dto, requireCode: false);
            if (error is not null) return BadRequest(new { message = error });

            error = await CheckReferencesAsync(dto, current.CategoryId, current.Unit);
            if (error is not null) return BadRequest(new { message = error });

            var name = dto.Name.Trim();
            var unit = dto.Unit.Trim();
            var description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            var now = DateTime.UtcNow;

            var affected = await db.Items.Where(e => e.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Name, name)
                .SetProperty(e => e.CategoryId, dto.CategoryId)
                .SetProperty(e => e.Unit, unit)
                .SetProperty(e => e.MinStock, dto.MinStock)
                .SetProperty(e => e.Description, description)
                .SetProperty(e => e.IsActive, dto.IsActive)
                .SetProperty(e => e.UpdatedAt, now));
            if (affected == 0) return NotFound();

            // ExecuteUpdate bypasses the change tracker, so the activity log entry is written here.
            await activity.LogChangeAsync("Update", "Item", id.ToString(), $"Update Item \"{name}\" #{id}",
                new Dictionary<string, object?>
                {
                    ["Name"] = current.Name,
                    ["CategoryId"] = current.CategoryId,
                    ["Unit"] = current.Unit,
                    ["MinStock"] = current.MinStock,
                    ["Description"] = current.Description,
                    ["IsActive"] = current.IsActive,
                },
                new Dictionary<string, object?>
                {
                    ["Name"] = name,
                    ["CategoryId"] = dto.CategoryId,
                    ["Unit"] = unit,
                    ["MinStock"] = dto.MinStock,
                    ["Description"] = description,
                    ["IsActive"] = dto.IsActive,
                });

            return NoContent();
        }

        /// <summary>Deactivated, not deleted, so stock and purchase history stay intact.</summary>
        [HttpDelete("delete/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Delete(int id)
        {
            var now = DateTime.UtcNow;
            var before = await db.Items.AsNoTracking().Where(e => e.Id == id)
                .Select(e => new { e.Name, e.IsActive }).FirstOrDefaultAsync();
            if (before is null) return NotFound();

            await db.Items.Where(e => e.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(e => e.IsActive, false)
                .SetProperty(e => e.UpdatedAt, now));

            if (before.IsActive)
                await activity.LogAsync("Delete", "Item", id.ToString(), $"Delete Item \"{before.Name}\" #{id}",
                    new Dictionary<string, object?> { ["IsActive"] = true },
                    new Dictionary<string, object?> { ["IsActive"] = false });

            return NoContent();
        }

        // ---------------- picture ----------------

        [HttpGet("get-image/{id:int}")]
        public async Task<IActionResult> GetImage(int id)
        {
            var image = await db.Items.AsNoTracking()
                .Where(e => e.Id == id && e.ImageData != null)
                .Select(e => new { e.ImageData, e.ImageContentType })
                .FirstOrDefaultAsync();

            if (image?.ImageData is null) return NotFound();
            return File(image.ImageData, image.ImageContentType ?? "image/jpeg");
        }

        [HttpPost("upload-image/{id:int}")]
        [Authorize(Roles = EditRole)]
        [RequestSizeLimit(MaxRequestBytes)]
        public async Task<IActionResult> UploadImage(int id, IFormFile file)
        {
            if (!await db.Items.AnyAsync(e => e.Id == id)) return NotFound();

            if (file is null || file.Length == 0)
                return BadRequest(new { message = "Choose a JPEG or PNG file." });

            var maxMb = await GetMaxUploadMbAsync();
            if (file.Length > maxMb * 1024L * 1024L)
                return BadRequest(new { message = $"The picture is too large (maximum {maxMb} MB)." });

            byte[] data;
            using (var ms = new MemoryStream((int)file.Length))
            {
                await file.CopyToAsync(ms);
                data = ms.ToArray();
            }

            // Checked from the file content, not from the extension or the browser content type.
            var contentType = DetectImageType(data);
            if (contentType is null)
                return BadRequest(new { message = "Only JPEG and PNG pictures are allowed." });

            var fileName = Path.GetFileName(file.FileName ?? "");
            if (fileName.Length > 200) fileName = fileName[^200..];
            var now = DateTime.UtcNow;

            var previousFile = await db.Items.AsNoTracking().Where(e => e.Id == id)
                .Select(e => e.ImageFileName).FirstOrDefaultAsync();

            await db.Items.Where(e => e.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(e => e.ImageData, data)
                .SetProperty(e => e.ImageContentType, contentType)
                .SetProperty(e => e.ImageFileName, string.IsNullOrWhiteSpace(fileName) ? null : fileName)
                .SetProperty(e => e.UpdatedAt, now));

            // The picture itself is not stored in the log, only its name and size.
            await activity.LogAsync("Update", "Item", id.ToString(), $"Upload picture of Item #{id}",
                new Dictionary<string, object?> { ["ImageFileName"] = previousFile },
                new Dictionary<string, object?> { ["ImageFileName"] = string.IsNullOrWhiteSpace(fileName) ? null : fileName, ["ImageBytes"] = data.Length });

            return NoContent();
        }

        [HttpDelete("delete-image/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> DeleteImage(int id)
        {
            var now = DateTime.UtcNow;
            var previous = await db.Items.AsNoTracking().Where(e => e.Id == id)
                .Select(e => new { e.ImageFileName, HasImage = e.ImageData != null }).FirstOrDefaultAsync();

            var affected = await db.Items.Where(e => e.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(e => e.ImageData, (byte[]?)null)
                .SetProperty(e => e.ImageContentType, (string?)null)
                .SetProperty(e => e.ImageFileName, (string?)null)
                .SetProperty(e => e.UpdatedAt, now));
            if (affected == 0) return NotFound();

            if (previous is { HasImage: true })
                await activity.LogAsync("Update", "Item", id.ToString(), $"Delete picture of Item #{id}",
                    new Dictionary<string, object?> { ["ImageFileName"] = previous.ImageFileName },
                    new Dictionary<string, object?> { ["ImageFileName"] = null });

            return NoContent();
        }

        // ---------------- helpers ----------------

        private async Task<int> GetMaxUploadMbAsync()
        {
            var raw = await db.AppParameterValues.AsNoTracking()
                .Where(v => v.IsActive && v.Parameter.IsActive && v.Parameter.Code == FileMaxParameter)
                .OrderBy(v => v.SortOrder).ThenBy(v => v.Id)
                .Select(v => v.Value)
                .FirstOrDefaultAsync();

            return int.TryParse(raw, out var mb) && mb > 0 ? mb : DefaultMaxMb;
        }

        private static string? DetectImageType(byte[] d)
        {
            if (d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return "image/jpeg";
            if (d.Length >= 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47
                && d[4] == 0x0D && d[5] == 0x0A && d[6] == 0x1A && d[7] == 0x0A) return "image/png";
            return null;
        }

        /// <summary>The category must be active and the unit must be in parameter UNIT
        /// (an inactive category or a removed unit is still accepted when it is the item's current one).</summary>
        private async Task<string?> CheckReferencesAsync(ItemDto dto, int? currentCategoryId, string? currentUnit)
        {
            var categoryOk = await db.Categories.AnyAsync(c => c.Id == dto.CategoryId
                && (c.IsActive || c.Id == currentCategoryId));
            if (!categoryOk) return "Category not found or inactive.";

            var unit = dto.Unit.Trim();
            if (unit == currentUnit) return null;

            var unitOk = await db.AppParameterValues.AnyAsync(v => v.IsActive && v.Parameter.IsActive
                && v.Parameter.Code == UnitParameter && v.Value == unit);
            return unitOk ? null : $"Unit {unit} is not in the unit list (Application Parameters, code {UnitParameter}).";
        }

        private static string? Validate(ItemDto dto, bool requireCode)
        {
            if (requireCode)
            {
                var code = (dto.Code ?? "").Trim();
                if (code.Length == 0) return "Code is required.";
                if (code.Length > 30) return "Code is too long (maximum 30 characters).";
                if (code.Any(char.IsWhiteSpace)) return "Code cannot contain spaces.";
            }

            if (string.IsNullOrWhiteSpace(dto.Name)) return "Name is required.";
            if (dto.Name.Trim().Length > 200) return "Name is too long (maximum 200 characters).";
            if (dto.CategoryId <= 0) return "Category is required.";
            if (string.IsNullOrWhiteSpace(dto.Unit)) return "Unit is required.";
            if (dto.Unit.Trim().Length > 20) return "Unit is too long (maximum 20 characters).";
            if (dto.MinStock < 0) return "Minimum stock cannot be negative.";
            if (decimal.Round(dto.MinStock, 2) != dto.MinStock) return "Minimum stock can have at most 2 decimal places.";
            if ((dto.Description ?? "").Trim().Length > 500) return "Description is too long (maximum 500 characters).";
            return null;
        }
    }
}