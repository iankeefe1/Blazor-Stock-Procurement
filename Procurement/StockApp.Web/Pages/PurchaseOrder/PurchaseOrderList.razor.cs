using System.Globalization;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Services.PurchaseOrder.Interface;

namespace StockApp.Web.Pages.PurchaseOrder
{
    public partial class PurchaseOrderList
    {
        [Inject] private IPurchaseOrderService PurchaseOrderService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;
        [Inject] private NavigationManager Nav { get; set; } = default!;

        private static readonly CultureInfo Money2 = new("id-ID");

        private MudTable<PurchaseOrderDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fNumber = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fSupplier = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fOrderDate = new(ColumnFilterType.Date);
        private readonly ColumnFilterState fExpectedDate = new(ColumnFilterType.Date);
        private readonly ColumnFilterState fType = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fStatus = new(ColumnFilterType.Text);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fNumber.IsActive) yield return (fNumber, fNumber.Describe("PO number"));
                if (fSupplier.IsActive) yield return (fSupplier, fSupplier.Describe("Supplier"));
                if (fOrderDate.IsActive) yield return (fOrderDate, fOrderDate.Describe("Order date"));
                if (fExpectedDate.IsActive) yield return (fExpectedDate, fExpectedDate.Describe("Expected"));
                if (fType.IsActive) yield return (fType, fType.Describe("Type"));
                if (fStatus.IsActive) yield return (fStatus, fStatus.Describe("Status"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        private static string Money(decimal value) => value.ToString("N2", Money2);

        private static Color StatusColor(string status) => status switch
        {
            "Draft" => Color.Default,
            "Approved" => Color.Info,
            "Partially Received" => Color.Warning,
            "Closed" => Color.Success,
            "Cancelled" => Color.Error,
            _ => Color.Default,
        };

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("poNumber", fNumber), ("supplier", fSupplier), ("orderDate", fOrderDate),
                ("expectedDate", fExpectedDate), ("orderType", fType), ("status", fStatus),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<PurchaseOrderDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await PurchaseOrderService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<PurchaseOrderDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<PurchaseOrderDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load purchase orders.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<PurchaseOrderDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fNumber, fSupplier, fOrderDate, fExpectedDate, fType, fStatus }) f.Clear();
            await OnFilterChanged();
        }

        private void GoToAdd() => Nav.NavigateTo("/transaksi/po/add");
        private void GoToEdit(PurchaseOrderDto po) => Nav.NavigateTo($"/transaksi/po/edit/{IdCodec.Encode(po.Id)}");

        private async Task ApproveAsync(PurchaseOrderDto po)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                "Approve purchase order",
                $"{po.PoNumber} ({po.SupplierName}, total {Money(po.Total)}) will be approved. An approved purchase order cannot be edited anymore.",
                yesText: "Approve",
                cancelText: "Cancel");

            if (confirmed != true) return;

            await RunAsync(() => PurchaseOrderService.ApproveAsync(po.Id), "Purchase order approved.");
        }

        private async Task CancelAsync(PurchaseOrderDto po)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                "Cancel purchase order",
                $"{po.PoNumber} ({po.SupplierName}) will be cancelled. This cannot be undone.",
                yesText: "Cancel purchase order",
                cancelText: "Keep");

            if (confirmed != true) return;

            await RunAsync(() => PurchaseOrderService.CancelAsync(po.Id), "Purchase order cancelled.");
        }

        private async Task RunAsync(Func<Task> action, string successText)
        {
            try
            {
                await action();
                Snackbar.Add(successText, Severity.Success);
            }
            catch (HttpRequestException)
            {
                Snackbar.Add("Cannot connect to the server.", Severity.Error);
            }
            catch (InvalidOperationException ex)
            {
                Snackbar.Add(ex.Message, Severity.Error);
            }

            await table.ReloadServerData();
        }
    }
}