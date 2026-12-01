using System.ComponentModel.DataAnnotations;

namespace StockApp.Shared.Dtos
{
    public class EmployeeDto
    {
        public int Id { get; set; }

        [Required, StringLength(30)]
        public string Nik { get; set; } = "";

        [Required, StringLength(150)]
        public string Name { get; set; } = "";

        [StringLength(150)]
        public string Email { get; set; } = "";

        [StringLength(100)]
        public string Position { get; set; } = "";

        public int? WarehouseId { get; set; }

        /// <summary>Hanya keluaran (nama gudang).</summary>
        public string? WarehouseName { get; set; }

        [StringLength(50)]
        public string Role { get; set; } = "";

        public bool IsActive { get; set; } = true;

        /// <summary>Hanya keluaran: karyawan ini sudah punya akun login.</summary>
        public bool HasAccount { get; set; }

        /// <summary>Hanya keluaran: username akun (sama dengan NIK).</summary>
        public string? UserName { get; set; }

        /// <summary>Masukan: buat akun login (username = NIK, password awal dari parameter PASS). Diabaikan kalau akun sudah ada.</summary>
        public bool CreateAccount { get; set; }
    }
}