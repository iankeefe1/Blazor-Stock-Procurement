namespace StockApp.Data.Entities
{
    /// <summary>Akun login. Satu karyawan satu akun; nama dan role diambil dari Employee.</summary>
    public class UserAuth : AuditableEntity
    {
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; } = null!;

        public string UserName { get; set; } = "";
        public string PasswordHash { get; set; } = "";

        public int FailedCount { get; set; }
        public DateTime? LockoutEnd { get; set; }
        public DateTime? LastLoginAt { get; set; }

        /// <summary>true = wajib ganti password saat login pertama (akun dibuat otomatis dengan password awal).</summary>
        public bool MustChangePassword { get; set; }
    }
}