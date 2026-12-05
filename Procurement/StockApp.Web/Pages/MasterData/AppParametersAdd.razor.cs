using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared;
using StockApp.Shared.Dtos;
using StockApp.Web.Dialogs;
using StockApp.Web.Services.Admin.Interface;
using System.Text.RegularExpressions;

namespace StockApp.Web.Pages.MasterData
{
    public partial class AppParametersAdd
    {
        [Inject] private IAppParameterService ParameterService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;
        [Inject] private NavigationManager Nav { get; set; } = default!;

        /// <summary>Empty = adding a new parameter, set = editing (opaque code of the id, see IdCodec).</summary>
        [Parameter] public string? Token { get; set; }
        private int? Id => IdCodec.Decode(Token);

        private bool IsEdit => Token is not null;

        private AppParameterDto model = New();
        private List<AppParameterValueDto> values = [];

        private bool loading;
        private bool saving;
        private bool notFound;
        private int? loadedId;

        // Flags as stored in the database. Used to lock the page.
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

            if (Id is null)                    // invalid or tampered code
            {
                notFound = true;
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

        // ---- flag rules ----
        // IsEditable (header), IsAddable (add value), IsEditableChild (edit value).
        // Delete (deactivate / remove value) is only allowed when all three are true.
        // When the header is locked the stored flags apply; otherwise the flags on screen apply (the API applies the header first).

        private bool HeaderLocked => IsEdit && !loadedEditable;
        private bool EffAddable => HeaderLocked ? loadedAddable : model.IsAddable;
        private bool EffEditableChild => HeaderLocked ? loadedEditableChild : model.IsEditableChild;
        private bool EffEditable => !HeaderLocked && model.IsEditable;

        private bool CanAdd => !IsEdit || EffAddable;
        private bool CanEditValue(AppParameterValueDto v) => !IsEdit || v.Id == 0 || EffEditableChild;
        private bool CanRemoveValue(AppParameterValueDto v) => !IsEdit || v.Id == 0 || (EffEditableChild && EffAddable);

        // Nothing can be saved: header locked, cannot add, cannot edit values.
        private bool ReadOnly => HeaderLocked && !loadedAddable && !loadedEditableChild;

        private List<string> LockNotes
        {
            get
            {
                var notes = new List<string>();
                if (!loadedEditable) notes.Add("The parameter is locked and cannot be changed.");
                if (!loadedAddable) notes.Add("New values cannot be added.");
                if (!loadedEditableChild) notes.Add("Existing values cannot be changed.");
                if (!(loadedEditable && loadedAddable && loadedEditableChild)) notes.Add("The parameter and its values cannot be deleted.");
                return notes;
            }
        }

        // ---- values table (dialog) ----

        private async Task OpenValueDialogAsync(AppParameterValueDto? existing)
        {
            var parameters = new DialogParameters<AppParameterValueDialog>
            {
                { x => x.Model, existing },
                { x => x.OtherValues, values.Where(v => !ReferenceEquals(v, existing)).Select(v => v.Value).ToList() },
            };
            var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseOnEscapeKey = true };

            var dialog = await DialogService.ShowAsync<AppParameterValueDialog>(
                existing is null ? "Add value" : "Edit value", parameters, options);
            var result = await dialog.Result;

            if (result is { Canceled: false, Data: AppParameterValueDto edited })
            {
                if (existing is null)
                {
                    values.Add(edited);
                }
                else
                {
                    existing.Value = edited.Value;      // the Id stays, so the database row is updated
                    existing.Label = edited.Label;
                }
            }
        }

        private void RemoveValue(AppParameterValueDto v) => values.Remove(v);

        // ---- save header + values together ----

        private async Task SaveAsync()
        {
            if (saving) return;
            error = null;

            codeError = !IsEdit && string.IsNullOrWhiteSpace(model.Code) ? "Code is required."
                      : !IsEdit && !CodePattern.IsMatch(model.Code.Trim()) ? "Code can only contain letters and digits, maximum 10 characters."
                      : null;
            nameError = string.IsNullOrWhiteSpace(model.Name) ? "Name is required." : null;
            if (codeError is not null || nameError is not null) return;

            if (values.Count == 0)
            {
                error = "Enter at least one value.";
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

                Snackbar.Add(IsEdit ? "Changes saved." : "Parameter added.", Severity.Success);
                Nav.NavigateTo("/master/applicationparameter");
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;      // e.g. code already in use (409), invalid value (400)
            }
            finally
            {
                saving = false;
            }
        }

        private void Back() => Nav.NavigateTo("/master/applicationparameter");
    }
}