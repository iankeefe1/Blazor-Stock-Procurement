using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Dialogs
{
    public partial class CategoryDialog
    {
        [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
        [Inject] private ICategoryService CategoryService { get; set; } = default!;

        /// <summary>The category being edited. Null means adding a new category.</summary>
        [Parameter] public CategoryDto? Model { get; set; }

        private bool IsEdit => Model is not null;

        private string name = "";
        private string description = "";
        private bool isActive = true;

        private string? nameError;
        private string? error;
        private bool saving;

        protected override void OnInitialized()
        {
            if (Model is null) return;

            name = Model.Name;
            description = Model.Description ?? "";
            isActive = Model.IsActive;
        }

        private async Task OnKeyDown(KeyboardEventArgs e)
        {
            if (e.Key == "Enter") await SaveAsync();
        }

        private async Task SaveAsync()
        {
            if (saving) return;

            nameError = string.IsNullOrWhiteSpace(name) ? "Name is required." : null;
            error = null;
            if (nameError is not null) return;

            saving = true;
            try
            {
                var dto = new CategoryDto
                {
                    Id = Model?.Id ?? 0,
                    Name = name.Trim(),
                    Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                    IsActive = IsEdit ? isActive : true,
                };

                if (IsEdit) await CategoryService.UpdateAsync(dto.Id, dto);
                else await CategoryService.CreateAsync(dto);

                MudDialog.Close(DialogResult.Ok(true));
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;      // e.g. name already in use (409 from the API)
            }
            finally
            {
                saving = false;
            }
        }

        private void Cancel() => MudDialog.Cancel();
    }
}