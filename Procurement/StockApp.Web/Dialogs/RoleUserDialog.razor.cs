using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Dialogs
{
    public partial class RoleUserDialog
    {
        [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
        [Inject] private IRoleUserService RoleUserService { get; set; } = default!;

        [Parameter] public int RoleId { get; set; }
        [Parameter] public string RoleName { get; set; } = "";

        private List<RoleUserDto> users = [];
        private IReadOnlyCollection<int> selected = new HashSet<int>();
        private string? error;
        private bool saving;

        protected override async Task OnInitializedAsync()
        {
            try
            {
                users = await RoleUserService.GetAssignableAsync(RoleId);
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;
            }
        }

        private async Task SaveAsync()
        {
            if (saving) return;

            var ids = selected.ToList();
            if (ids.Count == 0)
            {
                error = "Choose at least one user.";
                return;
            }

            error = null;
            saving = true;
            try
            {
                await RoleUserService.CreateAsync(new RoleUserCreateDto { RoleId = RoleId, EmployeeIds = ids });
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