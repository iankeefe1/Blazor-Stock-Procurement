using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.Admin.Interface;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Dialogs
{
    public partial class EmployeeDialog
    {
        [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
        [Inject] private IEmployeeService EmployeeService { get; set; } = default!;
        [Inject] private IWarehouseService WarehouseService { get; set; } = default!;
        [Inject] private IRoleService RoleService { get; set; } = default!;

        /// <summary>The employee being edited. Null means adding a new employee.</summary>
        [Parameter] public EmployeeDto? Model { get; set; }

        private bool IsEdit => Model is not null;

        // An account can only be created for a new employee, or an existing one without an account.
        private bool CanCreateAccount => !IsEdit || !Model!.HasAccount;

        private string nik = "";
        private string name = "";
        private string email = "";
        private string position = "";
        private int? warehouseId;
        private int? roleId;
        private bool isActive = true;
        private bool createAccount;

        private List<WarehouseDto> warehouses = [];
        private List<RoleDto> roles = [];

        private string? nikError;
        private string? nameError;
        private string? error;
        private bool saving;

        protected override async Task OnInitializedAsync()
        {
            if (Model is not null)
            {
                nik = Model.Nik;
                name = Model.Name;
                email = Model.Email;
                position = Model.Position;
                warehouseId = Model.WarehouseId;
                roleId = Model.RoleId;
                isActive = Model.IsActive;
            }
            else
            {
                createAccount = true;      // new employee: the account is created unless switched off
            }

            try
            {
                var all = await WarehouseService.GetAllAsync();
                // inactive warehouses are not offered, except the one this employee already uses
                warehouses = all.Where(w => w.IsActive || w.Id == warehouseId).ToList();

                var allRoles = await RoleService.GetAllAsync();
                roles = allRoles.Where(r => r.IsActive || r.Id == roleId).ToList();
            }
            catch (HttpRequestException)
            {
                error = "The warehouse and role lists could not be loaded. Close and reopen this dialog.";
            }
        }

        private async Task OnKeyDown(KeyboardEventArgs e)
        {
            if (e.Key == "Enter") await SaveAsync();
        }

        private async Task SaveAsync()
        {
            if (saving) return;

            nikError = string.IsNullOrWhiteSpace(nik) ? "NIK is required."
                     : nik.Any(char.IsWhiteSpace) ? "NIK cannot contain spaces."
                     : null;
            nameError = string.IsNullOrWhiteSpace(name) ? "Name is required." : null;
            error = null;
            if (nikError is not null || nameError is not null) return;

            saving = true;
            try
            {
                var accountRequested = CanCreateAccount && createAccount;

                var dto = new EmployeeDto
                {
                    Id = Model?.Id ?? 0,
                    Nik = nik.Trim(),
                    Name = name.Trim(),
                    Email = email.Trim(),
                    Position = position.Trim(),
                    WarehouseId = warehouseId,
                    RoleId = roleId,
                    IsActive = IsEdit ? isActive : true,
                    CreateAccount = accountRequested,
                };

                if (IsEdit) await EmployeeService.UpdateAsync(dto.Id, dto);
                else await EmployeeService.CreateAsync(dto);

                var message = IsEdit ? "Changes saved." : "Employee added.";
                if (accountRequested)
                    message += $" Login account created (username: {dto.Nik}, initial password from parameter PASS).";

                MudDialog.Close(DialogResult.Ok(message));
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;      // e.g. NIK already in use (409), parameter PASS empty (400)
            }
            finally
            {
                saving = false;
            }
        }

        private void Cancel() => MudDialog.Cancel();
    }
}