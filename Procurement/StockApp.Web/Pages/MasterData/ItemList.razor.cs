using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MudBlazor;
using StockApp.Shared;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Pages.MasterData
{
    public partial class ItemList
    {
        [Inject] private IItemService ItemService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;
        [Inject] private NavigationManager Nav { get; set; } = default!;
        [Inject] private IJSRuntime JS { get; set; } = default!;

        private MudTable<ItemDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;
        private int? downloadingId;

        private readonly ColumnFilterState fCode = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fName = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fCategory = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fUnit = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fActive = new(ColumnFilterType.Bool);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fCode.IsActive) yield return (fCode, fCode.Describe("Code"));
                if (fName.IsActive) yield return (fName, fName.Describe("Name"));
                if (fCategory.IsActive) yield return (fCategory, fCategory.Describe("Category"));
                if (fUnit.IsActive) yield return (fUnit, fUnit.Describe("Unit"));
                if (fActive.IsActive) yield return (fActive, fActive.Describe("Status", "Active", "Inactive"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("code", fCode), ("name", fName), ("category", fCategory),
                ("unit", fUnit), ("isActive", fActive),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<ItemDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await ItemService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<ItemDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<ItemDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load products.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<ItemDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fCode, fName, fCategory, fUnit, fActive }) f.Clear();
            await OnFilterChanged();
        }

        private void GoToAdd() => Nav.NavigateTo("/master/product/add");
        private void GoToEdit(ItemDto item) => Nav.NavigateTo($"/master/product/edit/{IdCodec.Encode(item.Id)}");

        /// <summary>Downloads the product picture with its original file name.</summary>
        private async Task DownloadImageAsync(ItemDto item)
        {
            if (downloadingId is not null) return;
            downloadingId = item.Id;
            try
            {
                var image = await ItemService.GetImageAsync(item.Id);
                if (image is null)
                {
                    Snackbar.Add("This product has no picture.", Severity.Warning);
                    await table.ReloadServerData();
                    return;
                }

                var extension = image.ContentType == "image/png" ? ".png" : ".jpg";
                var fileName = string.IsNullOrWhiteSpace(item.ImageFileName) ? $"{item.Code}{extension}" : item.ImageFileName;

                using var stream = new MemoryStream(image.Data);
                using var reference = new DotNetStreamReference(stream);
                await JS.InvokeVoidAsync("downloadFileFromStream", fileName, image.ContentType, reference);
            }
            catch (HttpRequestException)
            {
                Snackbar.Add("Cannot connect to the server.", Severity.Error);
            }
            catch (InvalidOperationException ex)
            {
                Snackbar.Add(ex.Message, Severity.Error);
            }
            finally
            {
                downloadingId = null;
            }
        }

        private async Task DeleteAsync(ItemDto product)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                "Deactivate product",
                $"{product.Code} - {product.Name} will be deactivated. " +
                "The data is kept and can be reactivated from the Edit page.",
                yesText: "Deactivate",
                cancelText: "Cancel");

            if (confirmed != true) return;

            try
            {
                await ItemService.DeleteAsync(product.Id);
                Snackbar.Add("Product deactivated.", Severity.Success);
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