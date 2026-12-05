using System.ComponentModel.DataAnnotations;

namespace StockApp.Shared.Dtos
{
    public class MenuDto
    {
        public int Id { get; set; }

        /// <summary>Page address without the leading slash. Output only; never changed.</summary>
        public string Path { get; set; } = "";

        [Required, StringLength(100)]
        public string Title { get; set; } = "";

        [StringLength(300)]
        public string? Description { get; set; }

        public string? Icon { get; set; }
        public string GroupName { get; set; } = "";
        public int SortOrder { get; set; }

        /// <summary>True = shown in the sidebar and in Role Access. False = sub page.</summary>
        public bool IsMenu { get; set; }
    }
}