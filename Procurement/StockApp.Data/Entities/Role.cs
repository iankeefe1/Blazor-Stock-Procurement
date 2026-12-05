namespace StockApp.Data.Entities
{
    public class Role : AuditableEntity
    {
        public string Name { get; set; } = "";
        public string? Description { get; set; }

        public ICollection<RoleUser> Users { get; set; } = new List<RoleUser>();
    }
}