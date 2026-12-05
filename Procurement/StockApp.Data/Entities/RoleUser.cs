namespace StockApp.Data.Entities
{
    /// <summary>The role of an employee. One row per employee (unique EmployeeId).</summary>
    public class RoleUser : AuditableEntity
    {
        public int RoleId { get; set; }
        public Role Role { get; set; } = default!;

        public int EmployeeId { get; set; }
        public Employee Employee { get; set; } = default!;
    }
}