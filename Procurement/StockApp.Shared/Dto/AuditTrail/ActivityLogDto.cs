namespace StockApp.Shared.Dtos
{
    public class ActivityLogDto
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }           // UTC
        public string? UserId { get; set; }
        public string UserName { get; set; } = "";
        public string Action { get; set; } = "";
        public string EntityName { get; set; } = "";
        public string EntityId { get; set; } = "";
        public string? Summary { get; set; }
        public string? IpAddress { get; set; }

        /// <summary>JSON. Only filled by get-by-id, not by the list.</summary>
        public string? OldValues { get; set; }
        public string? NewValues { get; set; }
    }
}