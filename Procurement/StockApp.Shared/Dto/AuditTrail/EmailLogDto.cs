namespace StockApp.Shared.Dtos
{
    public class EmailLogDto
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }           // UTC
        public string ToAddress { get; set; } = "";
        public string Subject { get; set; } = "";
        public string Purpose { get; set; } = "";
        public string Status { get; set; } = "";
        public string? ErrorMessage { get; set; }
    }
}