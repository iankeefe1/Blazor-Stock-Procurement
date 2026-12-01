namespace StockApp.Data.Entities
{
    // Skip this file if Category.cs already exists and matches the Categories table.
    public class Category : AuditableEntity
    {
        public string Name { get; set; } = "";
        public string? Description { get; set; }
    }
}