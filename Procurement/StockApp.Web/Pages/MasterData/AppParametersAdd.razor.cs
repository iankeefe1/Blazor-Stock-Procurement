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

        // Flag seperti yang tersimpan di database. Dipakai untuk mengunci halaman.
        private bool loadedEditable = true, loadedAddable = true, loadedEditableChild = true;

        private string? error, codeError, nameError;

        private static readonly Regex CodePattern = new(@"^[A-Za-z0-9]{1,10}$", RegexOptions.Compiled);

        private static AppParameterDto New() => new() { IsActive = true };

        protected override async Task OnParametersSetAsync()
        {
            if (loadedId == Id && !loading && (model.Id != 0 || !IsEdit)) return;
            loadedId = Id;

            error = codeError = nameError = null;
            notFound = false;
            loadedEditable = loadedAddable = loadedEditableChild = true;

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
                loadedEditable = found.IsEditable;
                loadedAddable = found.IsAddable;
                loadedEditableChild = found.IsEditableChild;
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

        // ---- aturan flag ----
        // IsEditable (header), IsAddable (tambah nilai), IsEditableChild (ubah nilai).
        // Hapus (nonaktifkan / hapus nilai) hanya boleh bila ketiganya true.
        // Kalau header terkunci, yang berlaku flag tersimpan; kalau tidak, flag di layar (API menerapkan header lebih dulu).

        private bool HeaderLocked => IsEdit && !loadedEditable;
        private bool EffAddable => HeaderLocked ? loadedAddable : model.IsAddable;
        private bool EffEditableChild => HeaderLocked ? loadedEditableChild : model.IsEditableChild;
        private bool EffEditable => !HeaderLocked && model.IsEditable;

        private bool CanAdd => !IsEdit || EffAddable;
        private bool CanEditValue(AppParameterValueDto v) => !IsEdit || v.Id == 0 || EffEditableChild;
        private bool CanRemoveValue(AppParameterValueDto v) => !IsEdit || v.Id == 0 || (EffEditableChild && EffAddable);

        // Tidak ada yang bisa disimpan: header terkunci, tidak bisa tambah, tidak bisa ubah nilai.
        private bool ReadOnly => HeaderLocked && !loadedAddable && !loadedEditableChild;

        private List<string> LockNotes
        {
            get
            {
                var notes = new List<string>();
                if (!loadedEditable) notes.Add("Data parameter terkunci dan tidak bisa diubah.");
                if (!loadedAddable) notes.Add("Nilai baru tidak bisa ditambahkan.");
                if (!loadedEditableChild) notes.Add("Nilai yang sudah ada tidak bisa diubah.");
                if (!(loadedEditable && loadedAddable && loadedEditableChild)) notes.Add("Parameter dan nilainya tidak bisa dihapus.");
                return notes;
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
                      : !IsEdit && !CodePattern.IsMatch(model.Code.Trim()) ? "Kode hanya boleh huruf dan angka, maksimal 10 karakter."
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
                    Code = model.Code.Trim().ToUpperInvariant(),
                    Name = model.Name.Trim(),
                    Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                    IsEditable = model.IsEditable,
                    IsAddable = model.IsAddable,
                    IsEditableChild = model.IsEditableChild,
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