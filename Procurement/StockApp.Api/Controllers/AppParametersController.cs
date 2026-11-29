using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockApp.Api.Querying;
using StockApp.Data;
using StockApp.Data.Entities;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

namespace StockApp.Api.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/app-parameters")]
    public class AppParametersController(AppDbContext db) : ControllerBase
    {
        // Role yang boleh menambah, mengubah, dan menonaktifkan parameter. Samakan dengan isi Employees.Role.
        private const string EditRole = "Administrator";

        private static readonly Regex CodePattern = new(@"^[A-Za-z0-9]{1,10}$", RegexOptions.Compiled);

        private static readonly Dictionary<string, FilterField<AppParameter>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["code"] = FilterFields.Text<AppParameter>(x => x.Code),
                ["name"] = FilterFields.Text<AppParameter>(x => x.Name),
                ["isActive"] = FilterFields.Bool<AppParameter>(x => x.IsActive),
            };

        // Untuk daftar: header + jumlah nilai (isi nilai tidak ikut).
        private static readonly Expression<Func<AppParameter, AppParameterDto>> ToListDto = e => new AppParameterDto
        {
            Id = e.Id,
            Code = e.Code,
            Name = e.Name,
            Description = e.Description,
            IsActive = e.IsActive,
            ValueCount = e.Values.Count(v => v.IsActive),
        };

        /// <summary>Daftar dengan filter per kolom dan paging, diproses di SQL.</summary>
        [HttpPost("search")]
        public async Task<ActionResult<PagedResult<AppParameterDto>>> Search(PagedRequest request)
        {
            var page = Math.Max(request.Page, 1);
            var pageSize = Math.Clamp(request.PageSize, 1, 100);

            IQueryable<AppParameter> query = db.AppParameters.AsNoTracking();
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
                .OrderBy(e => e.Code)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(ToListDto)
                .ToListAsync();

            return new PagedResult<AppParameterDto> { Items = items, TotalCount = total };
        }

        /// <summary>Satu parameter lengkap dengan nilainya.</summary>
        [HttpGet("{id:int}")]
        public async Task<ActionResult<AppParameterDto>> GetById(int id)
        {
            var p = await db.AppParameters.AsNoTracking()
                .Include(x => x.Values)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (p is null) return NotFound();
            return ToDto(p);
        }

        [HttpPost]
        [Authorize(Roles = EditRole)]
        public async Task<ActionResult<AppParameterDto>> Create(AppParameterDto dto)
        {
            var error = ValidateHeader(dto, isNew: true);
            if (error is not null) return BadRequest(new { message = error });

            var now = DateTime.UtcNow;
            var by = CurrentUser();

            var p = new AppParameter { Code = dto.Code.Trim().ToUpperInvariant(), IsActive = true, CreatedAt = now };
            ApplyHeader(p, dto, now, by);

            error = SaveValues(p, dto, now, by);
            if (error is not null) return BadRequest(new { message = error });

            db.AppParameters.Add(p);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Parameter tidak bisa disimpan. Pastikan kode belum dipakai, dan tidak ada nilai kembar." });
            }

            return CreatedAtAction(nameof(GetById), new { id = p.Id }, ToDto(p));
        }

        [HttpPut("{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int id, AppParameterDto dto)
        {
            var p = await db.AppParameters.Include(x => x.Values).FirstOrDefaultAsync(x => x.Id == id);
            if (p is null) return NotFound();

            var error = ValidateHeader(dto, isNew: false);
            if (error is not null) return BadRequest(new { message = error });

            var now = DateTime.UtcNow;
            var by = CurrentUser();

            ApplyHeader(p, dto, now, by);          // kode tidak ikut diubah

            error = SaveValues(p, dto, now, by);
            if (error is not null) return BadRequest(new { message = error });

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Parameter tidak bisa disimpan. Pastikan tidak ada nilai kembar." });
            }

            return NoContent();
        }

        /// <summary>Dinonaktifkan, bukan dihapus.</summary>
        [HttpDelete("{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Delete(int id)
        {
            var p = await db.AppParameters.FirstOrDefaultAsync(x => x.Id == id);
            if (p is null) return NotFound();

            p.IsActive = false;
            p.UpdatedAt = DateTime.UtcNow;
            p.UpdatedBy = CurrentUser();
            await db.SaveChangesAsync();
            return NoContent();
        }

        // ---------------- helper ----------------

        private string? CurrentUser() => User.Identity?.Name ?? User.FindFirst("name")?.Value;

        private static string? ValidateHeader(AppParameterDto dto, bool isNew)
        {
            if (isNew)
            {
                var code = (dto.Code ?? "").Trim();
                if (code.Length == 0) return "Kode wajib diisi.";
                if (!CodePattern.IsMatch(code)) return "Kode hanya boleh huruf dan angka, maksimal 10 karakter (tanpa spasi).";
            }

            if (string.IsNullOrWhiteSpace(dto.Name)) return "Nama wajib diisi.";
            if (dto.Name.Trim().Length > 150) return "Nama terlalu panjang (maksimal 150 karakter).";
            if (dto.Description is { Length: > 300 }) return "Deskripsi terlalu panjang (maksimal 300 karakter).";
            return null;
        }

        private static void ApplyHeader(AppParameter p, AppParameterDto dto, DateTime now, string? by)
        {
            p.Name = dto.Name.Trim();
            p.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            if (p.Id != 0) p.IsActive = dto.IsActive;
            p.UpdatedAt = now;
            p.UpdatedBy = by;
        }

        /// <summary>Memvalidasi dan menerapkan nilai ke entity. Mengembalikan pesan salah, atau null.</summary>
        private static string? SaveValues(AppParameter p, AppParameterDto dto, DateTime now, string? by)
        {
            var incoming = dto.Values
                .Select(v => new AppParameterValueDto
                {
                    Id = v.Id,
                    Value = (v.Value ?? "").Trim(),
                    Label = string.IsNullOrWhiteSpace(v.Label) ? null : v.Label.Trim(),
                })
                .Where(v => v.Value.Length > 0)
                .ToList();

            if (incoming.Count == 0) return "Isi minimal satu nilai.";

            foreach (var v in incoming)
            {
                if (v.Value.Length > 500) return "Nilai terlalu panjang (maksimal 500 karakter).";
                if (v.Label is { Length: > 150 }) return "Label terlalu panjang (maksimal 150 karakter).";
            }

            if (incoming.Select(v => v.Value).Distinct(StringComparer.OrdinalIgnoreCase).Count() != incoming.Count)
                return "Ada nilai yang kembar.";

            // Nomor urut berikutnya = nomor tertinggi yang pernah ada + 1 (dihitung sebelum ada yang dihapus).
            var nextSeq = p.Values
                .Select(v => v.Code.Length > p.Code.Length && int.TryParse(v.Code[p.Code.Length..], out var n) ? n : 0)
                .DefaultIfEmpty(0).Max() + 1;

            // nilai yang tidak ada lagi di kiriman dihapus
            var keepIds = incoming.Where(v => v.Id != 0).Select(v => v.Id).ToHashSet();
            foreach (var gone in p.Values.Where(v => !keepIds.Contains(v.Id)).ToList())
                p.Values.Remove(gone);

            for (var i = 0; i < incoming.Count; i++)
            {
                var src = incoming[i];
                var existing = src.Id == 0 ? null : p.Values.FirstOrDefault(v => v.Id == src.Id);

                if (existing is null)
                {
                    p.Values.Add(new AppParameterValue
                    {
                        Code = p.Code + (nextSeq++).ToString("D4"),
                        Value = src.Value,
                        Label = src.Label,
                        SortOrder = i + 1,
                        CreatedAt = now,
                        UpdatedAt = now,
                        UpdatedBy = by,
                    });
                }
                else
                {
                    existing.Value = src.Value;
                    existing.Label = src.Label;
                    existing.SortOrder = i + 1;
                    existing.IsActive = true;
                    existing.UpdatedAt = now;
                    existing.UpdatedBy = by;
                }
            }

            return null;
        }

        private static AppParameterDto ToDto(AppParameter p) => new()
        {
            Id = p.Id,
            Code = p.Code,
            Name = p.Name,
            Description = p.Description,
            IsActive = p.IsActive,
            ValueCount = p.Values.Count(v => v.IsActive),
            Values = p.Values
                .Where(v => v.IsActive)
                .OrderBy(v => v.SortOrder).ThenBy(v => v.Id)
                .Select(v => new AppParameterValueDto { Id = v.Id, Code = v.Code, Value = v.Value, Label = v.Label })
                .ToList(),
        };
    }
}