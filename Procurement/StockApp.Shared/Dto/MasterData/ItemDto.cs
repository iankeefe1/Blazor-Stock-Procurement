using System.ComponentModel.DataAnnotations;

namespace StockApp.Shared.Dtos
{
    public class ItemDto
    {
        public int Id { get; set; }

        [Required]
        [StringLength(30)]
        public string Code { get; set; } = "";

        [Required]
        [StringLength(200)]
        public string Name { get; set; } = "";

        public int CategoryId { get; set; }

        /// <summary>Output only.</summary>
        public string CategoryName { get; set; } = "";

        [Required]
        [StringLength(20)]
        public string Unit { get; set; } = "";

        public decimal MinStock { get; set; }

        [StringLength(500)]
        public string? Description { get; set; }

        /// <summary>Output only. The picture itself is fetched separately (get-image).</summary>
        public bool HasImage { get; set; }

        /// <summary>Output only.</summary>
        public string? ImageFileName { get; set; }

        public bool IsActive { get; set; } = true;
    }
}