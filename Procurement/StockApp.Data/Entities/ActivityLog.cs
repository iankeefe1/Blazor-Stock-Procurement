namespace StockApp.Data.Entities
{
    /// <summary>One row per action: who did what to which record, with the values before and after as JSON.</summary>
    public class ActivityLog
    {
        public long Id { get; set; }
        public string? UserId { get; set; }
        public string UserName { get; set; } = "";
        public string Action { get; set; } = "";          // Create, Update, Delete, Read
        public string EntityName { get; set; } = "";      // e.g. Item, Employee
        public string EntityId { get; set; } = "";
        public string? Summary { get; set; }
        public string? OldValues { get; set; }            // JSON, only the fields that changed
        public string? NewValues { get; set; }            // JSON
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }           // UTC
    }
}