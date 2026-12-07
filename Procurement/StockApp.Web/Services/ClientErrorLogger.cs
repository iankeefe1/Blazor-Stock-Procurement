using System.Net.Http.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using StockApp.Shared.Dtos;

namespace StockApp.Web.Services
{
    /// <summary>
    /// Sends every error (and critical) message that Blazor or the app logs to the API, where it is stored
    /// in the Error Log with Source = "Web". Unhandled exceptions in components end up here too.
    /// </summary>
    public sealed class ClientErrorLoggerProvider(IServiceProvider services) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ClientErrorLogger(services, categoryName);
        public void Dispose() { }

        private sealed class ClientErrorLogger(IServiceProvider services, string category) : ILogger
        {
            [ThreadStatic] private static bool sending;   // never log the failure of sending a log

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) =>
                logLevel >= LogLevel.Error
                && !category.StartsWith("System.Net.Http", StringComparison.Ordinal)
                && !category.StartsWith("Microsoft.Extensions.Http", StringComparison.Ordinal);

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                                    Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(logLevel) || sending) return;

                var message = formatter(state, exception);
                if (string.IsNullOrWhiteSpace(message)) message = exception?.Message ?? "Unknown error";

                _ = SendAsync(new ClientErrorDto
                {
                    Level = logLevel == LogLevel.Critical ? "Critical" : "Error",
                    Message = message,
                    ExceptionType = exception?.GetType().FullName,
                    StackTrace = exception?.ToString(),
                    Path = TryGetPath(),
                });
            }

            private string? TryGetPath()
            {
                try
                {
                    return new Uri(services.GetRequiredService<NavigationManager>().Uri).PathAndQuery;
                }
                catch
                {
                    return null;
                }
            }

            private async Task SendAsync(ClientErrorDto dto)
            {
                sending = true;
                try
                {
                    var http = services.GetRequiredService<HttpClient>();
                    await http.PostAsJsonAsync("api/client-errors", dto);
                }
                catch
                {
                    // Not signed in, API down, ...: the error stays in the browser console only.
                }
                finally
                {
                    sending = false;
                }
            }
        }
    }
}