namespace StockApp.Data.Entities
{
    /// <summary>One row per email the system sent or tried to send. The body is not stored.</summary>
    public class EmailLog
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }           // UTC
        public string ToAddress { get; set; } = "";
        public string Subject { get; set; } = "";
        public string Purpose { get; set; } = "General";  // e.g. Password reset
        public string Status { get; set; } = "";          // Sent, Failed, Not configured
        public string? ErrorMessage { get; set; }
    }
}