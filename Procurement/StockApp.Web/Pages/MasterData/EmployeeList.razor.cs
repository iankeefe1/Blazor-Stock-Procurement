using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Dialogs;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Pages.MasterData
{
    public partial class EmployeeList
    {
        [Inject] private IEmployeeService EmployeeService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;

        private MudTable<EmployeeDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fNik = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fName = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fPosition = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fWarehouse = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fRole = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fActive = new(ColumnFilterType.Bool);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fNik.IsActive) yield return (fNik, fNik.Describe("NIK"));
                if (fName.IsActive) yield return (fName, fName.Describe("Name"));
                if (fPosition.IsActive) yield return (fPosition, fPosition.Describe("Position"));
                if (fWarehouse.IsActive) yield return (fWarehouse, fWarehouse.Describe("Warehouse"));
                if (fRole.IsActive) yield return (fRole, fRole.Describe("Role"));
                if (fActive.IsActive) yield return (fActive, fActive.Describe("Status", "Active", "Inactive"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("nik", fNik), ("name", fName), ("position", fPosition),
                ("warehouse", fWarehouse), ("role", fRole), ("isActive", fActive),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<EmployeeDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await EmployeeService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<EmployeeDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<EmployeeDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load employees.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<EmployeeDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fNik, fName, fPosition, fWarehouse, fRole, fActive }) f.Clear();
            await OnFilterChanged();
        }

        /// <summary>model = null means adding a new employee.</summary>
        private async Task OpenDialogAsync(EmployeeDto? model)
        {
            var parameters = new DialogParameters<EmployeeDialog> { { x => x.Model, model } };
            var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseOnEscapeKey = true };

            var dialog = await DialogService.ShowAsync<EmployeeDialog>(
                model is null ? "Add employee" : "Edit employee", parameters, options);
            var result = await dialog.Result;

            if (result is { Canceled: false })
            {
                Snackbar.Add(result.Data as string ?? "Saved.", Severity.Success);
                await table.ReloadServerData();
            }
        }

        private async Task DeleteAsync(EmployeeDto employee)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                "Deactivate employee",
                $"{employee.Nik} - {employee.Name} will be deactivated and cannot sign in. " +
                "The data is kept and can be reactivated with the Edit button.",
                yesText: "Deactivate",
                cancelText: "Cancel");

            if (confirmed != true) return;

            try
            {
                await EmployeeService.DeleteAsync(employee.Id);
                Snackbar.Add("Employee deactivated.", Severity.Success);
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