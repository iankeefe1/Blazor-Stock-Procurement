namespace StockApp.Data.Entities
{
    /// <summary>One row per error: unhandled exceptions in the API and errors reported by the web app.</summary>
    public class ErrorLog
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }           // UTC
        public string Source { get; set; } = "";          // Api, Web
        public string Level { get; set; } = "";           // Warning, Error, Critical
        public string Message { get; set; } = "";
        public string? ExceptionType { get; set; }
        public string? StackTrace { get; set; }
        public string? RequestPath { get; set; }
        public string? HttpMethod { get; set; }
        public int? StatusCode { get; set; }
        public string? UserId { get; set; }
        public string? TraceId { get; set; }
    }
}