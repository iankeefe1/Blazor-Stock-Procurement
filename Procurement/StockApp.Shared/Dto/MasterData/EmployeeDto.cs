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

        /// <summary>Output only (warehouse name).</summary>
        public string? WarehouseName { get; set; }

        /// <summary>Input: the role of the employee (null = no role). Choose it from the Role page.</summary>
        public int? RoleId { get; set; }

        /// <summary>Output only (role name).</summary>
        public string? RoleName { get; set; }

        public bool IsActive { get; set; } = true;

        /// <summary>Output only: this employee already has a login account.</summary>
        public bool HasAccount { get; set; }

        /// <summary>Output only: account username (same as the NIK).</summary>
        public string? UserName { get; set; }

        /// <summary>Input: create a login account (username = NIK, initial password from parameter PASS). Ignored when the account already exists.</summary>
        public bool CreateAccount { get; set; }
    }
}