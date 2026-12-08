using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockApp.Data.Entities;

namespace StockApp.Api.Auditing
{
    /// <summary>
    /// Writes an activity log row for every record that is added, changed or deleted through EF Core
    /// (SaveChanges). Values before and after are stored as JSON, only for the fields that changed.
    /// A deactivation (IsActive true -> false, which is what the Delete buttons do) is logged as "Delete".
    /// Not covered: ExecuteUpdate / ExecuteDelete (they bypass the change tracker): log those with IActivityLogger.
    /// </summary>
    public sealed class AuditSaveChangesInterceptor(
        IHttpContextAccessor http,
        ILogger<AuditSaveChangesInterceptor> logger) : SaveChangesInterceptor
    {
        // Tables that are logs themselves.
        private static readonly HashSet<string> SkipEntities = ["ActivityLog", "LoginLog", "ErrorLog", "PasswordResetToken", "EmailLog"];

        // Never written to the log (technical or secret). Binary columns (pictures) are skipped automatically.
        private static readonly HashSet<string> SkipProperties = ["CreatedAt", "UpdatedAt", "RowVersion", "PasswordHash"];

        private static readonly string[] TitleProperties = ["Name", "Title", "Code", "UserName"];

        private sealed class Pending
        {
            public required EntityEntry Entry { get; init; }
            public required string Action { get; init; }
            public required string EntityName { get; init; }
            public string? EntityId { get; set; }
            public string? Title { get; set; }
            public Dictionary<string, object?>? Old { get; set; }
            public Dictionary<string, object?>? New { get; set; }
        }

        private List<Pending> _pending = [];

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Capture(eventData.Context);
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            Capture(eventData.Context);
            return base.SavingChanges(eventData, result);
        }

        public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
        {
            _pending = [];
            return base.SaveChangesFailedAsync(eventData, cancellationToken);
        }

        public override async ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            var list = _pending;
            _pending = [];                         // the nested save below must not see these again

            if (list.Count > 0 && eventData.Context is { } ctx)
            {
                try
                {
                    var (userId, userName, ip) = AuditContext.Current(http);
                    var now = DateTime.UtcNow;
                    var rows = new List<ActivityLog>();

                    foreach (var p in list)
                    {
                        if (p.Action == "Create")
                        {
                            p.EntityId = KeyOf(p.Entry);                       // the generated id exists now
                            p.Title = TitleOf(p.Entry);
                            p.New = Values(p.Entry, original: false);
                        }

                        rows.Add(new ActivityLog
                        {
                            UserId = userId,
                            UserName = AuditContext.Shorten(userName, 256),
                            Action = p.Action,
                            EntityName = p.EntityName,
                            EntityId = AuditContext.Shorten(p.EntityId ?? "", 50),
                            Summary = AuditContext.Shorten(
                                $"{p.Action} {p.EntityName}" + (p.Title is null ? "" : $" \"{p.Title}\"") + $" #{p.EntityId}", 300),
                            OldValues = AuditContext.Serialize(p.Old),
                            NewValues = AuditContext.Serialize(p.New),
                            IpAddress = ip,
                            CreatedAt = now,
                        });
                    }

                    ctx.Set<ActivityLog>().AddRange(rows);
                    await ctx.SaveChangesAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    // A logging problem must never break the user's save (it already succeeded).
                    logger.LogError(ex, "Activity log could not be written.");
                }
            }

            return await base.SavedChangesAsync(eventData, result, cancellationToken);
        }

        public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
        {
            _pending = [];                         // use async SaveChangesAsync (all controllers do)
            return base.SavedChanges(eventData, result);
        }

        // ---------------- capture (before the save: original values are still available) ----------------

        private void Capture(DbContext? ctx)
        {
            _pending = [];
            if (ctx is null) return;

            foreach (var e in ctx.ChangeTracker.Entries().ToList())
            {
                if (e.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

                var entity = e.Metadata.ClrType.Name;
                if (SkipEntities.Contains(entity)) continue;

                switch (e.State)
                {
                    case EntityState.Added:
                        _pending.Add(new Pending { Entry = e, Action = "Create", EntityName = entity });
                        break;

                    case EntityState.Modified:
                        {
                            var old = new Dictionary<string, object?>();
                            var now = new Dictionary<string, object?>();
                            foreach (var p in e.Properties.Where(p => p.IsModified && Include(p)))
                            {
                                if (Equals(p.OriginalValue, p.CurrentValue)) continue;
                                old[p.Metadata.Name] = p.OriginalValue;
                                now[p.Metadata.Name] = p.CurrentValue;
                            }
                            if (now.Count == 0) continue;           // only timestamps changed

                            var deactivated = old.TryGetValue("IsActive", out var o) && o is true
                                              && now.TryGetValue("IsActive", out var n) && n is false;

                            _pending.Add(new Pending
                            {
                                Entry = e,
                                Action = deactivated ? "Delete" : "Update",
                                EntityName = entity,
                                EntityId = KeyOf(e),
                                Title = TitleOf(e),
                                Old = old,
                                New = now,
                            });
                            break;
                        }

                    case EntityState.Deleted:
                        _pending.Add(new Pending
                        {
                            Entry = e,
                            Action = "Delete",
                            EntityName = entity,
                            EntityId = KeyOf(e),
                            Title = TitleOf(e),
                            Old = Values(e, original: true),
                        });
                        break;
                }
            }
        }

        private static bool Include(PropertyEntry p) =>
            !SkipProperties.Contains(p.Metadata.Name) && p.Metadata.ClrType != typeof(byte[]);

        private static Dictionary<string, object?> Values(EntityEntry e, bool original) =>
            e.Properties.Where(Include).ToDictionary(
                p => p.Metadata.Name,
                p => original ? p.OriginalValue : p.CurrentValue);

        private static string KeyOf(EntityEntry e) =>
            string.Join("-", e.Metadata.FindPrimaryKey()!.Properties.Select(p => e.Property(p.Name).CurrentValue));

        private static string? TitleOf(EntityEntry e)
        {
            foreach (var name in TitleProperties)
            {
                if (e.Metadata.FindProperty(name) is null) continue;
                var value = e.Property(name).CurrentValue?.ToString();
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            return null;
        }
    }
}