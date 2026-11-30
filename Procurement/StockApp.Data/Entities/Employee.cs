namespace StockApp.Data.Entities
{
    public class Employee : AuditableEntity
    {
        public string Nik { get; set; } = "";
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string Position { get; set; } = "";

        public int? WarehouseId { get; set; }
        public Warehouse? Warehouse { get; set; }

        public string Role { get; set; } = "";        // sementara teks; nanti jadi relasi ke tabel Role
    }
}