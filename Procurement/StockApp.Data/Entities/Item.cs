namespace StockApp.Data.Entities
{
    // Replaces the old Item.cs: UnitId / Unit navigation are gone, Unit is now a text code
    // taken from application parameter UNIT. Picture columns added.
    public class Item : AuditableEntity
    {
        public string Code { get; set; } = "";
        public string Name { get; set; } = "";

        public int CategoryId { get; set; }
        public Category Category { get; set; } = null!;

        public string Unit { get; set; } = "";          // e.g. PCS, from parameter UNIT
        public decimal MinStock { get; set; }
        public string? Description { get; set; }

        public byte[]? ImageData { get; set; }          // JPEG or PNG bytes
        public string? ImageContentType { get; set; }   // image/jpeg or image/png
        public string? ImageFileName { get; set; }
    }
}