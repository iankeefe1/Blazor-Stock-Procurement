namespace StockApp.Shared.Dtos
{
    public class ErrorLogDto
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }           // UTC
        public string Source { get; set; } = "";
        public string Level { get; set; } = "";
        public string Message { get; set; } = "";
        public string? ExceptionType { get; set; }
        public string? RequestPath { get; set; }
        public string? HttpMethod { get; set; }
        public int? StatusCode { get; set; }
        public string? UserId { get; set; }
        public string? TraceId { get; set; }

        /// <summary>Only filled by get-by-id, not by the list.</summary>
        public string? StackTrace { get; set; }
    }

    /// <summary>An error reported by the web app (Blazor) to the API.</summary>
    public class ClientErrorDto
    {
        public string Level { get; set; } = "Error";
        public string Message { get; set; } = "";
        public string? ExceptionType { get; set; }
        public string? StackTrace { get; set; }
        public string? Path { get; set; }
    }
}