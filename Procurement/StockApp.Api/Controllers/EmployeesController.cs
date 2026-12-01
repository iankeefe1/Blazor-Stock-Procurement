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
        // Role yang boleh menambah, mengubah, dan menonaktifkan karyawan. Samakan dengan isi Employees.Role.
        private const string EditRole = "Administrator";

        // Kode parameter yang berisi password awal akun baru.
        private const string DefaultPasswordCode = "PASS";

        private static readonly Dictionary<string, FilterField<Employee>> FilterColumns =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["nik"] = FilterFields.Text<Employee>(x => x.Nik),
                ["name"] = FilterFields.Text<Employee>(x => x.Name),
                ["email"] = FilterFields.Text<Employee>(x => x.Email),
                ["position"] = FilterFields.Text<Employee>(x => x.Position),
                ["warehouse"] = FilterFields.Text<Employee>(x => x.Warehouse!.Name),
                ["role"] = FilterFields.Text<Employee>(x => x.Role),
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
            Role = e.Role,
            IsActive = e.IsActive,
            HasAccount = db.UserAuths.Any(u => u.EmployeeId == e.Id),
            UserName = db.UserAuths.Where(u => u.EmployeeId == e.Id).Select(u => u.UserName).FirstOrDefault(),
        };

        #region api endpoints
        /// <summary>Daftar dengan filter per kolom dan paging, diproses di SQL.</summary>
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
                return Conflict(new { message = $"NIK {nik} sudah dipakai." });

            var employee = new Employee
            {
                Nik = nik,
                Name = dto.Name.Trim(),
                Email = (dto.Email ?? "").Trim(),
                Position = (dto.Position ?? "").Trim(),
                WarehouseId = dto.WarehouseId,
                Role = (dto.Role ?? "").Trim(),
                IsActive = true,
            };
            db.Employees.Add(employee);

            if (dto.CreateAccount)
            {
                var accountError = await AddAccountAsync(employee);
                if (accountError is not null) return accountError is ObjectResult r ? new ObjectResult(r.Value) { StatusCode = r.StatusCode } : StatusCode(500);
            }

            // Karyawan dan akun disimpan sekaligus: keduanya berhasil, atau keduanya batal.
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new { message = "Data tidak bisa disimpan. Pastikan NIK dan username belum dipakai." });
            }

            var saved = await db.Employees.AsNoTracking().Where(e => e.Id == employee.Id).Select(ToDto).FirstAsync();
            return CreatedAtAction(nameof(GetById), new { id = employee.Id }, saved);
        }

        [HttpPut("update/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Update(int id, EmployeeDto dto)
        {
            var employee = await db.Employees.FirstOrDefaultAsync(e => e.Id == id);
            if (employee is null) return NotFound();

            var error = await ValidateAsync(dto, isNew: false);
            if (error is not null) return BadRequest(new { message = error });

            if (employee.IsActive && !dto.IsActive && await IsSelfAsync(id))
                return BadRequest(new { message = "Tidak bisa menonaktifkan karyawan yang sedang dipakai untuk login." });

            // NIK tidak diubah (dipakai sebagai username).
            employee.Name = dto.Name.Trim();
            employee.Email = (dto.Email ?? "").Trim();
            employee.Position = (dto.Position ?? "").Trim();
            employee.WarehouseId = dto.WarehouseId;
            employee.Role = (dto.Role ?? "").Trim();
            employee.IsActive = dto.IsActive;

            // Karyawan lama yang belum punya akun juga bisa dibuatkan di sini.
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
                return Conflict(new { message = "Data tidak bisa disimpan. Pastikan username belum dipakai." });
            }

            return NoContent();
        }

        /// <summary>Dinonaktifkan, bukan dihapus. Karyawan nonaktif otomatis tidak bisa login.</summary>
        [HttpDelete("delete/{id:int}")]
        [Authorize(Roles = EditRole)]
        public async Task<IActionResult> Delete(int id)
        {
            var employee = await db.Employees.FirstOrDefaultAsync(e => e.Id == id);
            if (employee is null) return NotFound();

            if (await IsSelfAsync(id))
                return BadRequest(new { message = "Tidak bisa menonaktifkan karyawan yang sedang dipakai untuk login." });

            employee.IsActive = false;
            await db.SaveChangesAsync();
            return NoContent();
        }

#endregion

        #region helper

        // ---------------- helper ----------------


        private async Task<string?> ValidateAsync(EmployeeDto dto, bool isNew)
        {
            if (isNew)
            {
                var nik = (dto.Nik ?? "").Trim();
                if (nik.Length == 0) return "NIK wajib diisi.";
                if (nik.Length > 30) return "NIK terlalu panjang (maksimal 30 karakter).";
                if (nik.Any(char.IsWhiteSpace)) return "NIK tidak boleh mengandung spasi.";
            }

            if (string.IsNullOrWhiteSpace(dto.Name)) return "Nama wajib diisi.";
            if (dto.Name.Trim().Length > 150) return "Nama terlalu panjang (maksimal 150 karakter).";

            var email = (dto.Email ?? "").Trim();
            if (email.Length > 150) return "Email terlalu panjang (maksimal 150 karakter).";
            if (email.Length > 0 && !new EmailAddressAttribute().IsValid(email)) return "Format email tidak valid.";

            if ((dto.Position ?? "").Trim().Length > 100) return "Posisi terlalu panjang (maksimal 100 karakter).";
            if ((dto.Role ?? "").Trim().Length > 50) return "Role terlalu panjang (maksimal 50 karakter).";

            if (dto.WarehouseId is int wid && !await db.Warehouses.AnyAsync(w => w.Id == wid))
                return "Gudang tidak ditemukan.";

            return null;
        }

        /// <summary>Menyiapkan akun login (belum disimpan). Mengembalikan hasil error, atau null kalau siap.</summary>
        private async Task<IActionResult?> AddAccountAsync(Employee employee)
        {
            var userName = employee.Nik;
            if (await db.UserAuths.AnyAsync(u => u.UserName == userName))
                return Conflict(new { message = $"Username {userName} sudah dipakai akun lain." });

            var password = await db.AppParameterValues
                .Where(v => v.IsActive && v.Parameter.IsActive && v.Parameter.Code == DefaultPasswordCode)
                .OrderBy(v => v.SortOrder).ThenBy(v => v.Id)
                .Select(v => v.Value)
                .FirstOrDefaultAsync();

            if (string.IsNullOrEmpty(password))
                return BadRequest(new { message = $"Parameter {DefaultPasswordCode} (password awal) belum diisi, akun belum bisa dibuat." });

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

        /// <summary>Apakah karyawan ini adalah akun yang sedang dipakai login.</summary>
        private async Task<bool> IsSelfAsync(int employeeId)
        {
            if (!int.TryParse(User.FindFirst("sub")?.Value, out var userId)) return false;
            return await db.UserAuths.AnyAsync(u => u.Id == userId && u.EmployeeId == employeeId);
        }

        #endregion
    }
}