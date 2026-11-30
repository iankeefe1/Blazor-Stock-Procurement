using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Dialogs
{
    public partial class EmployeeDialog
    {
        [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
        [Inject] private IEmployeeService EmployeeService { get; set; } = default!;
        [Inject] private IWarehouseService WarehouseService { get; set; } = default!;

        /// <summary>Karyawan yang diubah. Kosong (null) berarti menambah karyawan baru.</summary>
        [Parameter] public EmployeeDto? Model { get; set; }

        private bool IsEdit => Model is not null;

        // Akun hanya bisa dibuat untuk karyawan baru, atau karyawan lama yang belum punya akun.
        private bool CanCreateAccount => !IsEdit || !Model!.HasAccount;

        private string nik = "";
        private string name = "";
        private string email = "";
        private string position = "";
        private int? warehouseId;
        private string role = "";
        private bool isActive = true;
        private bool createAccount;

        private List<WarehouseDto> warehouses = [];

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
                role = Model.Role;
                isActive = Model.IsActive;
            }
            else
            {
                createAccount = true;      // karyawan baru: akun dibuat otomatis kecuali dimatikan
            }

            try
            {
                var all = await WarehouseService.GetAllAsync();
                // gudang nonaktif tidak ditawarkan, kecuali yang sedang dipakai karyawan ini
                warehouses = all.Where(w => w.IsActive || w.Id == warehouseId).ToList();
            }
            catch (HttpRequestException)
            {
                error = "Daftar gudang tidak dapat dimuat. Tutup lalu buka lagi dialog ini.";
            }
        }

        private async Task OnKeyDown(KeyboardEventArgs e)
        {
            if (e.Key == "Enter") await SaveAsync();
        }

        private async Task SaveAsync()
        {
            if (saving) return;

            nikError = string.IsNullOrWhiteSpace(nik) ? "NIK wajib diisi."
                     : nik.Any(char.IsWhiteSpace) ? "NIK tidak boleh mengandung spasi."
                     : null;
            nameError = string.IsNullOrWhiteSpace(name) ? "Nama wajib diisi." : null;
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
                    Role = role.Trim(),
                    IsActive = IsEdit ? isActive : true,
                    CreateAccount = accountRequested,
                };

                if (IsEdit) await EmployeeService.UpdateAsync(dto.Id, dto);
                else await EmployeeService.CreateAsync(dto);

                var message = IsEdit ? "Perubahan disimpan." : "Karyawan ditambahkan.";
                if (accountRequested)
                    message += $" Akun login dibuat (username: {dto.Nik}, password awal dari parameter PASS).";

                MudDialog.Close(DialogResult.Ok(message));
            }
            catch (HttpRequestException)
            {
                error = "Tidak dapat terhubung ke server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;      // mis. NIK sudah dipakai (409), parameter PASS kosong (400)
            }
            finally
            {
                saving = false;
            }
        }

        private void Cancel() => MudDialog.Cancel();
    }
}