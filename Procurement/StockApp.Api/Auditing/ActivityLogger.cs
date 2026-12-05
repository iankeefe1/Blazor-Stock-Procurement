using StockApp.Data;
using StockApp.Data.Entities;

namespace StockApp.Api.Auditing
{
    public sealed class ActivityLogger(AppDbContext db, IHttpContextAccessor http, ILogger<ActivityLogger> logger) : IActivityLogger
    {
        public async Task LogAsync(string action, string entityName, string entityId, string? summary = null,
                                   IDictionary<string, object?>? oldValues = null, IDictionary<string, object?>? newValues = null)
        {
            try
            {
                var (userId, userName, ip) = AuditContext.Current(http);
                db.ActivityLogs.Add(new ActivityLog
                {
                    UserId = userId,
                    UserName = AuditContext.Shorten(userName, 256),
                    Action = action,
                    EntityName = AuditContext.Shorten(entityName, 100),
                    EntityId = AuditContext.Shorten(entityId, 50),
                    Summary = AuditContext.Shorten(summary ?? $"{action} {entityName} #{entityId}", 300),
                    OldValues = AuditContext.Serialize(oldValues),
                    NewValues = AuditContext.Serialize(newValues),
                    IpAddress = ip,
                    CreatedAt = DateTime.UtcNow,
                });
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Activity log could not be written.");   // never break the request
            }
        }

        public Task LogChangeAsync(string action, string entityName, string entityId, string? summary,
                                   IDictionary<string, object?> oldValues, IDictionary<string, object?> newValues)
        {
            var old = new Dictionary<string, object?>();
            var now = new Dictionary<string, object?>();
            foreach (var (key, value) in newValues)
            {
                oldValues.TryGetValue(key, out var before);
                if (Equals(before, value)) continue;
                old[key] = before;
                now[key] = value;
            }

            return now.Count == 0 ? Task.CompletedTask : LogAsync(action, entityName, entityId, summary, old, now);
        }
    }
}