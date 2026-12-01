using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Dialogs;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Pages.MasterData
{
    public partial class CategoryList
    {
        [Inject] private ICategoryService CategoryService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;

        private MudTable<CategoryDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fName = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fDescription = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fActive = new(ColumnFilterType.Bool);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fName.IsActive) yield return (fName, fName.Describe("Name"));
                if (fDescription.IsActive) yield return (fDescription, fDescription.Describe("Description"));
                if (fActive.IsActive) yield return (fActive, fActive.Describe("Status", "Active", "Inactive"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("name", fName), ("description", fDescription), ("isActive", fActive),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<CategoryDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await CategoryService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<CategoryDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<CategoryDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load categories.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<CategoryDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fName, fDescription, fActive }) f.Clear();
            await OnFilterChanged();
        }

        /// <summary>model = null means adding a new category.</summary>
        private async Task OpenDialogAsync(CategoryDto? model)
        {
            var parameters = new DialogParameters<CategoryDialog> { { x => x.Model, model } };
            var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseOnEscapeKey = true };

            var dialog = await DialogService.ShowAsync<CategoryDialog>(
                model is null ? "Add category" : "Edit category", parameters, options);
            var result = await dialog.Result;

            if (result is { Canceled: false })
            {
                Snackbar.Add(model is null ? "Category added." : "Changes saved.", Severity.Success);
                await table.ReloadServerData();
            }
        }

        private async Task DeleteAsync(CategoryDto category)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                "Deactivate category",
                $"{category.Name} will be deactivated. " +
                "The data is kept and can be reactivated with the Edit button.",
                yesText: "Deactivate",
                cancelText: "Cancel");

            if (confirmed != true) return;

            try
            {
                await CategoryService.DeleteAsync(category.Id);
                Snackbar.Add("Category deactivated.", Severity.Success);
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