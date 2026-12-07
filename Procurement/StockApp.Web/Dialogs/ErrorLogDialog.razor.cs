using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.AuditTrail.Interface;

namespace StockApp.Web.Dialogs
{
    public partial class ErrorLogDialog
    {
        [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
        [Inject] private IErrorLogService ErrorLogService { get; set; } = default!;

        /// <summary>The row that was clicked (without the stack trace).</summary>
        [Parameter, EditorRequired] public ErrorLogDto Row { get; set; } = default!;

        private string? stackTrace;
        private string? error;
        private bool loading = true;

        protected override async Task OnInitializedAsync()
        {
            try
            {
                var full = await ErrorLogService.GetByIdAsync(Row.Id);
                if (full is null)
                    error = "This entry no longer exists.";
                else
                    stackTrace = full.StackTrace;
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

        private static string Local(DateTime utc) =>
            DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

        private void Close() => MudDialog.Close();
    }
}