using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Dialogs;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Pages.MasterData
{
    public partial class AppParametersAdd
    {
        [Inject] private IAppParameterService ParameterService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;
        [Inject] private NavigationManager Nav { get; set; } = default!;

        /// <summary>Kosong = tambah parameter baru, ada = ubah.</summary>
        [Parameter] public int? Id { get; set; }

        private bool IsEdit => Id.HasValue;

        private AppParameterDto model = New();
        private List<AppParameterValueDto> values = [];

        private bool loading;
        private bool saving;
        private bool notFound;
        private int? loadedId;

        private string? error, codeError, nameError;

        private static readonly Regex CodePattern = new(@"^[A-Za-z0-9_.\-]+$", RegexOptions.Compiled);

        private static AppParameterDto New() => new() { IsActive = true };

        protected override async Task OnParametersSetAsync()
        {
            if (loadedId == Id && !loading && (model.Id != 0 || !IsEdit)) return;
            loadedId = Id;

            error = codeError = nameError = null;
            notFound = false;

            if (!IsEdit)
            {
                model = New();
                values = [];
                return;
            }

            loading = true;
            try
            {
                var found = await ParameterService.GetByIdAsync(Id!.Value);
                if (found is null)
                {
                    notFound = true;
                    return;
                }

                model = found;
                values = found.Values;
            }
            catch (HttpRequestException)
            {
                error = "Tidak dapat terhubung ke server.";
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

        // ---- tabel nilai (dialog) ----

        private async Task OpenValueDialogAsync(AppParameterValueDto? existing)
        {
            var parameters = new DialogParameters<AppParameterValueDialog>
            {
                { x => x.Model, existing },
                { x => x.OtherValues, values.Where(v => !ReferenceEquals(v, existing)).Select(v => v.Value).ToList() },
            };
            var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseOnEscapeKey = true };

            var dialog = await DialogService.ShowAsync<AppParameterValueDialog>(
                existing is null ? "Tambah nilai" : "Ubah nilai", parameters, options);
            var result = await dialog.Result;

            if (result is { Canceled: false, Data: AppParameterValueDto edited })
            {
                if (existing is null)
                {
                    values.Add(edited);
                }
                else
                {
                    existing.Value = edited.Value;      // Id tetap, supaya baris di database ikut diperbarui
                    existing.Label = edited.Label;
                }
            }
        }

        private void RemoveValue(AppParameterValueDto v) => values.Remove(v);

        // ---- simpan header + nilai sekaligus ----

        private async Task SaveAsync()
        {
            if (saving) return;
            error = null;

            codeError = !IsEdit && string.IsNullOrWhiteSpace(model.Code) ? "Kode wajib diisi."
                      : !IsEdit && !CodePattern.IsMatch(model.Code.Trim()) ? "Kode hanya boleh huruf, angka, titik, garis bawah, dan strip."
                      : null;
            nameError = string.IsNullOrWhiteSpace(model.Name) ? "Nama wajib diisi." : null;
            if (codeError is not null || nameError is not null) return;

            if (values.Count == 0)
            {
                error = "Isi minimal satu nilai.";
                return;
            }

            saving = true;
            try
            {
                var dto = new AppParameterDto
                {
                    Id = Id ?? 0,
                    Code = model.Code.Trim(),
                    Name = model.Name.Trim(),
                    Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                    IsActive = IsEdit ? model.IsActive : true,
                    Values = values,
                };

                if (IsEdit) await ParameterService.UpdateAsync(Id!.Value, dto);
                else await ParameterService.CreateAsync(dto);

                Snackbar.Add(IsEdit ? "Perubahan disimpan." : "Parameter ditambahkan.", Severity.Success);
                Nav.NavigateTo("/master/applicationparameter");
            }
            catch (HttpRequestException)
            {
                error = "Tidak dapat terhubung ke server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;      // mis. kode sudah dipakai (409), nilai tidak valid (400)
            }
            finally
            {
                saving = false;
            }
        }

        private void Back() => Nav.NavigateTo("/master/applicationparameter");
    }
}