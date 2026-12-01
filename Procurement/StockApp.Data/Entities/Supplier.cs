namespace StockApp.Data.Entities
{
    // Skip this file if Supplier.cs already exists and matches the Suppliers table.
    public class Supplier : AuditableEntity
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";
        public string? ContactPerson { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
    }
}