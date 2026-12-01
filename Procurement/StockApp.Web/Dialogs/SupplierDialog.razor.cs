using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Dialogs
{
    public partial class SupplierDialog
    {
        [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
        [Inject] private ISupplierService SupplierService { get; set; } = default!;

        /// <summary>The supplier being edited. Null means adding a new supplier.</summary>
        [Parameter] public SupplierDto? Model { get; set; }

        private bool IsEdit => Model is not null;

        private string code = "";
        private string name = "";
        private string contactPerson = "";
        private string phone = "";
        private string email = "";
        private string address = "";
        private bool isActive = true;

        private string? codeError;
        private string? nameError;
        private string? phoneError;
        private string? emailError;
        private string? error;
        private bool saving;

        protected override void OnInitialized()
        {
            if (Model is null) return;

            code = Model.Code;
            name = Model.Name;
            contactPerson = Model.ContactPerson ?? "";
            phone = Model.Phone ?? "";
            email = Model.Email ?? "";
            address = Model.Address ?? "";
            isActive = Model.IsActive;
        }

        private async Task OnKeyDown(KeyboardEventArgs e)
        {
            if (e.Key == "Enter") await SaveAsync();
        }

        private async Task SaveAsync()
        {
            if (saving) return;

            codeError = string.IsNullOrWhiteSpace(code) ? "Code is required."
                      : code.Any(char.IsWhiteSpace) ? "Code cannot contain spaces."
                      : null;
            nameError = string.IsNullOrWhiteSpace(name) ? "Name is required." : null;
            phoneError = phone.Trim().Length > 0 && phone.Any(c => !(char.IsDigit(c) || " +-()".Contains(c)))
                ? "Phone can only contain digits, spaces and + - ( )." : null;
            emailError = email.Trim().Length > 0 && !new EmailAddressAttribute().IsValid(email.Trim())
                ? "Email format is not valid." : null;
            error = null;

            if (codeError is not null || nameError is not null || phoneError is not null || emailError is not null)
                return;

            saving = true;
            try
            {
                var dto = new SupplierDto
                {
                    Id = Model?.Id ?? 0,
                    Code = code.Trim(),
                    Name = name.Trim(),
                    ContactPerson = Clean(contactPerson),
                    Phone = Clean(phone),
                    Email = Clean(email),
                    Address = Clean(address),
                    IsActive = IsEdit ? isActive : true,
                };

                if (IsEdit) await SupplierService.UpdateAsync(dto.Id, dto);
                else await SupplierService.CreateAsync(dto);

                MudDialog.Close(DialogResult.Ok(true));
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;      // e.g. code already in use (409 from the API)
            }
            finally
            {
                saving = false;
            }
        }

        private static string? Clean(string value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private void Cancel() => MudDialog.Cancel();
    }
}