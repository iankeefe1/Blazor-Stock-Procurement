namespace StockApp.Api.Auditing
{
    /// <summary>
    /// Manual activity log entries, for actions the automatic interceptor cannot see
    /// (ExecuteUpdate / ExecuteDelete, reads, and later: Post, Cancel, Approve).
    /// Saves through the request's DbContext, so call it after your own SaveChanges / ExecuteUpdate.
    /// </summary>
    public interface IActivityLogger
    {
        Task LogAsync(string action, string entityName, string entityId, string? summary = null,
                      IDictionary<string, object?>? oldValues = null, IDictionary<string, object?>? newValues = null);

        /// <summary>Compares the two sets and logs only the fields that differ. Does nothing when nothing differs.</summary>
        Task LogChangeAsync(string action, string entityName, string entityId, string? summary,
                            IDictionary<string, object?> oldValues, IDictionary<string, object?> newValues);
    }
}