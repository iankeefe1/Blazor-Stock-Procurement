namespace StockApp.Data.Entities
{
    /// <summary>A menu a role may access. Composite key (RoleId, MenuId).</summary>
    public class RoleMenu
    {
        public int RoleId { get; set; }
        public Role Role { get; set; } = default!;

        public int MenuId { get; set; }
        public Menu Menu { get; set; } = default!;
    }
}