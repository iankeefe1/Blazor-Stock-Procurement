using System.Text.Json;

namespace StockApp.Api.Auditing
{
    /// <summary>Who is doing the current request, and from where.</summary>
    internal static class AuditContext
    {
        public static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

        public static (string? UserId, string UserName, string? Ip) Current(IHttpContextAccessor accessor)
        {
            var http = accessor.HttpContext;
            var user = http?.User;
            var id = user?.FindFirst("sub")?.Value;
            var name = user?.FindFirst("name")?.Value ?? user?.Identity?.Name;
            return (id, string.IsNullOrWhiteSpace(name) ? "system" : name, http?.Connection.RemoteIpAddress?.ToString());
        }

        public static string? Serialize(IDictionary<string, object?>? values) =>
            values is null || values.Count == 0 ? null : JsonSerializer.Serialize(values, Json);

        public static string Shorten(string text, int max) => text.Length <= max ? text : text[..max];
    }
}