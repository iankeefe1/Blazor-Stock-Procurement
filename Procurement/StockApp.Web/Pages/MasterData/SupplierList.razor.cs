using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Dialogs;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Pages.MasterData
{
    public partial class SupplierList
    {
        [Inject] private ISupplierService SupplierService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;

        private MudTable<SupplierDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fCode = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fName = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fContact = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fPhone = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fEmail = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fActive = new(ColumnFilterType.Bool);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fCode.IsActive) yield return (fCode, fCode.Describe("Code"));
                if (fName.IsActive) yield return (fName, fName.Describe("Name"));
                if (fContact.IsActive) yield return (fContact, fContact.Describe("Contact person"));
                if (fPhone.IsActive) yield return (fPhone, fPhone.Describe("Phone"));
                if (fEmail.IsActive) yield return (fEmail, fEmail.Describe("Email"));
                if (fActive.IsActive) yield return (fActive, fActive.Describe("Status", "Active", "Inactive"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("code", fCode), ("name", fName), ("contactPerson", fContact),
                ("phone", fPhone), ("email", fEmail), ("isActive", fActive),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<SupplierDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await SupplierService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<SupplierDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<SupplierDto> { Items = [], TotalItems = totalCount };
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;
            }
            catch (Exception)
            {
                error = "Failed to load suppliers.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<SupplierDto> { Items = [], TotalItems = 0 };
        }

        private async Task OnFilterChanged()
        {
            if (table.CurrentPage != 0)
                table.NavigateTo(Page.First);
            else
                await table.ReloadServerData();
        }

        private async Task ClearFilter(ColumnFilterState state)
        {
            state.Clear();
            await OnFilterChanged();
        }

        private async Task ClearAll()
        {
            foreach (var f in new[] { fCode, fName, fContact, fPhone, fEmail, fActive }) f.Clear();
            await OnFilterChanged();
        }

        /// <summary>model = null means adding a new supplier.</summary>
        private async Task OpenDialogAsync(SupplierDto? model)
        {
            var parameters = new DialogParameters<SupplierDialog> { { x => x.Model, model } };
            var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseOnEscapeKey = true };

            var dialog = await DialogService.ShowAsync<SupplierDialog>(
                model is null ? "Add supplier" : "Edit supplier", parameters, options);
            var result = await dialog.Result;

            if (result is { Canceled: false })
            {
                Snackbar.Add(model is null ? "Supplier added." : "Changes saved.", Severity.Success);
                await table.ReloadServerData();
            }
        }

        private async Task DeleteAsync(SupplierDto supplier)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                "Deactivate supplier",
                $"{supplier.Code} - {supplier.Name} will be deactivated. " +
                "The data is kept and can be reactivated with the Edit button.",
                yesText: "Deactivate",
                cancelText: "Cancel");

            if (confirmed != true) return;

            try
            {
                await SupplierService.DeleteAsync(supplier.Id);
                Snackbar.Add("Supplier deactivated.", Severity.Success);
                await table.ReloadServerData();
            }
            catch (HttpRequestException)
            {
                Snackbar.Add("Cannot connect to the server.", Severity.Error);
            }
            catch (InvalidOperationException ex)
            {
                Snackbar.Add(ex.Message, Severity.Error);
            }
        }
    }
}