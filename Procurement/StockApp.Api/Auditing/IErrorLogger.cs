using StockApp.Data;
using StockApp.Data.Entities;

namespace StockApp.Api.Auditing
{
    public interface IErrorLogger
    {
        Task LogAsync(string source, string level, string message, string? exceptionType = null, string? stackTrace = null,
                      string? path = null, string? method = null, int? statusCode = null, string? userId = null, string? traceId = null);
    }

    /// <summary>
    /// Writes an error log row in its OWN scope and DbContext, so a broken request context cannot prevent the log.
    /// Never throws: logging must not make things worse.
    /// </summary>
    public sealed class ErrorLogger(IServiceScopeFactory scopes, ILogger<ErrorLogger> logger) : IErrorLogger
    {
        public async Task LogAsync(string source, string level, string message, string? exceptionType = null, string? stackTrace = null,
                                   string? path = null, string? method = null, int? statusCode = null, string? userId = null, string? traceId = null)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.ErrorLogs.Add(new ErrorLog
                {
                    CreatedAt = DateTime.UtcNow,
                    Source = source,
                    Level = level,
                    Message = Shorten(message, 1000),
                    ExceptionType = exceptionType is null ? null : Shorten(exceptionType, 200),
                    StackTrace = stackTrace,
                    RequestPath = path is null ? null : Shorten(path, 300),
                    HttpMethod = method is null ? null : Shorten(method, 10),
                    StatusCode = statusCode,
                    UserId = userId is null ? null : Shorten(userId, 450),
                    TraceId = traceId is null ? null : Shorten(traceId, 64),
                });
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error log could not be written.");
            }
        }

        private static string Shorten(string text, int max) => text.Length <= max ? text : text[..max];
    }
}