using System.ComponentModel.DataAnnotations;

namespace StockApp.Shared.Dtos
{
    public class RoleDto
    {
        public int Id { get; set; }

        [Required, StringLength(50)]
        public string Name { get; set; } = "";

        [StringLength(300)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        /// <summary>Output only: number of employees that have this role.</summary>
        public int UserCount { get; set; }
    }
}