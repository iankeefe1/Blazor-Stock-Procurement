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

        /// <summary>The employee's role (one at most). Replaces the old Role text column.</summary>
        public RoleUser? RoleUser { get; set; }
    }
}