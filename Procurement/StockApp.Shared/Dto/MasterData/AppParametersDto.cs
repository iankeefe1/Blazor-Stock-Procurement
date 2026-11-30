using System.ComponentModel.DataAnnotations;

namespace StockApp.Shared.Dtos
{
    /// <summary>Satu parameter. Di daftar hanya header + ValueCount; di halaman ubah ikut membawa Values.</summary>
    public class AppParameterDto
    {
        public int Id { get; set; }

        /// <summary>Kode singkat, maksimal 10 karakter (huruf besar dan angka), mis. PASS.</summary>
        [Required, StringLength(10)]
        public string Code { get; set; } = "";

        [Required, StringLength(150)]
        public string Name { get; set; } = "";

        [StringLength(300)]
        public string? Description { get; set; }

        /// <summary>false = data parameter (header) tidak bisa diubah.</summary>
        public bool IsEditable { get; set; } = true;

        /// <summary>false = nilai (detail) baru tidak bisa ditambahkan.</summary>
        public bool IsAddable { get; set; } = true;

        /// <summary>false = nilai (detail) yang sudah ada tidak bisa diubah.</summary>
        public bool IsEditableChild { get; set; } = true;

        /// <summary>Hapus (nonaktifkan parameter / hapus nilai) hanya boleh bila ketiga flag di atas true.</summary>
        public bool CanDelete => IsEditable && IsAddable && IsEditableChild;

        public bool IsActive { get; set; } = true;

        /// <summary>Jumlah nilai aktif (dipakai di daftar).</summary>
        public int ValueCount { get; set; }

        public List<AppParameterValueDto> Values { get; set; } = new();
    }

    public class AppParameterValueDto
    {
        public int Id { get; set; }                       // 0 = nilai baru

        /// <summary>Dibuat otomatis oleh API: kode parameter + urutan, mis. PASS0001. Isian dari halaman diabaikan.</summary>
        public string Code { get; set; } = "";

        [StringLength(500)]
        public string Value { get; set; } = "";

        [StringLength(150)]
        public string? Label { get; set; }
    }
}