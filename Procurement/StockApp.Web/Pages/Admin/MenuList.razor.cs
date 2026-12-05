using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Dialogs;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Pages.Admin
{
    public partial class MenuList
    {
        [Inject] private IMenuService MenuService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;

        private MudTable<MenuDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fPath = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fTitle = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fDescription = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fGroup = new(ColumnFilterType.Text);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fPath.IsActive) yield return (fPath, fPath.Describe("Path"));
                if (fTitle.IsActive) yield return (fTitle, fTitle.Describe("Page name"));
                if (fDescription.IsActive) yield return (fDescription, fDescription.Describe("Description"));
                if (fGroup.IsActive) yield return (fGroup, fGroup.Describe("Group"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("path", fPath), ("title", fTitle), ("description", fDescription), ("groupName", fGroup),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<MenuDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await MenuService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<MenuDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<MenuDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load pages.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<MenuDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fPath, fTitle, fDescription, fGroup }) f.Clear();
            await OnFilterChanged();
        }

        private async Task OpenDialogAsync(MenuDto model)
        {
            var parameters = new DialogParameters<MenuDialog> { { x => x.Model, model } };
            var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseOnEscapeKey = true };

            var dialog = await DialogService.ShowAsync<MenuDialog>("Edit page", parameters, options);
            var result = await dialog.Result;

            if (result is { Canceled: false })
            {
                Snackbar.Add("Changes saved.", Severity.Success);
                await table.ReloadServerData();
            }
        }
    }
}