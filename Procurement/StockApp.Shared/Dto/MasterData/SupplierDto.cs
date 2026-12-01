using System.ComponentModel.DataAnnotations;

namespace StockApp.Shared.Dtos
{
    public class SupplierDto
    {
        public int Id { get; set; }

        [Required]
        [StringLength(20)]
        public string Code { get; set; } = "";

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = "";

        [StringLength(100)]
        public string? ContactPerson { get; set; }

        [StringLength(30)]
        public string? Phone { get; set; }

        [StringLength(150)]
        public string? Email { get; set; }

        [StringLength(300)]
        public string? Address { get; set; }

        public bool IsActive { get; set; } = true;
    }
}