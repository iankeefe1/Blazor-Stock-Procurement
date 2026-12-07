namespace StockApp.Shared.Dtos
{
    public class LoginLogDto
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }           // UTC
        public string UserName { get; set; } = "";
        public string? UserId { get; set; }
        public bool Success { get; set; }
        public string? FailReason { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
    }
}