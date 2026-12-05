namespace StockApp.Data.Entities
{
    public class Menu : AuditableEntity
    {
        public string Path { get; set; } = "";
        public string Title { get; set; } = "";
        public string? Description { get; set; }
        public string? Icon { get; set; }
        public string GroupName { get; set; } = "";
        public int SortOrder { get; set; }
        public bool IsMenu { get; set; } = true;
    }
}