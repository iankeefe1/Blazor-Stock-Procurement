using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Dialogs
{
    public partial class MenuDialog
    {
        [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
        [Inject] private IMenuService MenuService { get; set; } = default!;

        /// <summary>The page being edited.</summary>
        [Parameter, EditorRequired] public MenuDto Model { get; set; } = default!;

        private string title = "";
        private string description = "";
        private string? titleError;
        private string? error;
        private bool saving;

        protected override void OnInitialized()
        {
            title = Model.Title;
            description = Model.Description ?? "";
        }

        private async Task SaveAsync()
        {
            if (saving) return;

            titleError = string.IsNullOrWhiteSpace(title) ? "Page name is required." : null;
            error = null;
            if (titleError is not null) return;

            saving = true;
            try
            {
                // Only the page name and description are sent for change; the path stays as it is.
                var dto = new MenuDto
                {
                    Id = Model.Id,
                    Path = Model.Path,
                    Title = title.Trim(),
                    Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                };

                await MenuService.UpdateAsync(dto.Id, dto);
                MudDialog.Close(DialogResult.Ok(true));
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
                saving = false;
            }
        }

        private void Cancel() => MudDialog.Cancel();
    }
}