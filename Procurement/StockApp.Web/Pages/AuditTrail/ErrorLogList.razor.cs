using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Dialogs;
using StockApp.Web.Services.AuditTrail.Interface;

namespace StockApp.Web.Pages.AuditTrail
{
    public partial class ErrorLogList
    {
        [Inject] private IErrorLogService ErrorLogService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;

        private MudTable<ErrorLogDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fTime = new(ColumnFilterType.Date);
        private readonly ColumnFilterState fSource = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fLevel = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fMessage = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fException = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fMethod = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fPath = new(ColumnFilterType.Text);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fTime.IsActive) yield return (fTime, fTime.Describe("Time"));
                if (fSource.IsActive) yield return (fSource, fSource.Describe("Source"));
                if (fLevel.IsActive) yield return (fLevel, fLevel.Describe("Level"));
                if (fMessage.IsActive) yield return (fMessage, fMessage.Describe("Message"));
                if (fException.IsActive) yield return (fException, fException.Describe("Exception"));
                if (fMethod.IsActive) yield return (fMethod, fMethod.Describe("Method"));
                if (fPath.IsActive) yield return (fPath, fPath.Describe("Path"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        // Times are stored in UTC; show them in the browser's time zone.
        private static string Local(DateTime utc) =>
            DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

        private static Color LevelColor(string level) => level switch
        {
            "Warning" => Color.Warning,
            "Error" => Color.Error,
            "Critical" => Color.Dark,
            _ => Color.Default,
        };

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("createdAt", fTime), ("source", fSource), ("level", fLevel), ("message", fMessage),
                ("exceptionType", fException), ("httpMethod", fMethod), ("requestPath", fPath),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<ErrorLogDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await ErrorLogService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<ErrorLogDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<ErrorLogDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load the error log.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<ErrorLogDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fTime, fSource, fLevel, fMessage, fException, fMethod, fPath }) f.Clear();
            await OnFilterChanged();
        }

        private async Task OpenDetailAsync(ErrorLogDto row)
        {
            var parameters = new DialogParameters<ErrorLogDialog> { { x => x.Row, row } };
            var options = new DialogOptions { MaxWidth = MaxWidth.Large, FullWidth = true, CloseOnEscapeKey = true };
            await DialogService.ShowAsync<ErrorLogDialog>("Error detail", parameters, options);
        }
    }
}