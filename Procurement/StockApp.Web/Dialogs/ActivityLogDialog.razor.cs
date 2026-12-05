using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.Admin.Interface;
using StockApp.Web.Services.AuditTrail.Interface;
using System.Text.Json;

namespace StockApp.Web.Dialogs
{
    public partial class ActivityLogDialog
    {
        [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
        [Inject] private IActivityLogService ActivityLogService { get; set; } = default!;

        /// <summary>The row that was clicked (without the JSON values).</summary>
        [Parameter, EditorRequired] public ActivityLogDto Row { get; set; } = default!;

        private sealed record Change(string Field, string Before, string After);

        private List<Change> changes = [];
        private string? oldJson;
        private string? newJson;
        private string? error;
        private bool loading = true;

        private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

        protected override async Task OnInitializedAsync()
        {
            try
            {
                var full = await ActivityLogService.GetByIdAsync(Row.Id);
                if (full is null)
                {
                    error = "This entry no longer exists.";
                    return;
                }

                var old = Parse(full.OldValues);
                var now = Parse(full.NewValues);
                oldJson = Format(full.OldValues);
                newJson = Format(full.NewValues);

                // Union of the fields, in the order they were written.
                var fields = old.Keys.Concat(now.Keys.Where(k => !old.ContainsKey(k))).ToList();
                changes = fields
                    .Select(f => new Change(f, old.GetValueOrDefault(f, "-"), now.GetValueOrDefault(f, "-")))
                    .ToList();
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;
            }
            finally
            {
                loading = false;
            }
        }

        private static Dictionary<string, string> Parse(string? json)
        {
            var result = new Dictionary<string, string>();
            if (string.IsNullOrWhiteSpace(json)) return result;

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return result;

            foreach (var p in doc.RootElement.EnumerateObject())
                result[p.Name] = p.Value.ValueKind == JsonValueKind.Null ? "(empty)" : p.Value.ToString();
            return result;
        }

        private static string? Format(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            using var doc = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(doc.RootElement, Pretty);
        }

        private static string Local(DateTime utc) =>
            DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

        private void Close() => MudDialog.Close();
    }
}