using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Dialogs;
using StockApp.Web.Services.AuditTrail.Interface;

namespace StockApp.Web.Pages.AuditTrail
{
    public partial class ActivityLogList
    {
        [Inject] private IActivityLogService ActivityLogService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;

        private MudTable<ActivityLogDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fTime = new(ColumnFilterType.Date);
        private readonly ColumnFilterState fUser = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fAction = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fEntity = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fEntityId = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fSummary = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fIp = new(ColumnFilterType.Text);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fTime.IsActive) yield return (fTime, fTime.Describe("Time"));
                if (fUser.IsActive) yield return (fUser, fUser.Describe("User"));
                if (fAction.IsActive) yield return (fAction, fAction.Describe("Action"));
                if (fEntity.IsActive) yield return (fEntity, fEntity.Describe("Entity"));
                if (fEntityId.IsActive) yield return (fEntityId, fEntityId.Describe("ID"));
                if (fSummary.IsActive) yield return (fSummary, fSummary.Describe("Summary"));
                if (fIp.IsActive) yield return (fIp, fIp.Describe("IP"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        // Times are stored in UTC; show them in the browser's time zone.
        private static string Local(DateTime utc) =>
            DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

        private static Color ActionColor(string action) => action switch
        {
            "Create" => Color.Success,
            "Update" => Color.Info,
            "Delete" => Color.Error,
            _ => Color.Default,
        };

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("createdAt", fTime), ("userName", fUser), ("action", fAction), ("entityName", fEntity),
                ("entityId", fEntityId), ("summary", fSummary), ("ipAddress", fIp),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<ActivityLogDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await ActivityLogService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<ActivityLogDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<ActivityLogDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load the activity log.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<ActivityLogDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fTime, fUser, fAction, fEntity, fEntityId, fSummary, fIp }) f.Clear();
            await OnFilterChanged();
        }

        private async Task OpenDetailAsync(ActivityLogDto row)
        {
            var parameters = new DialogParameters<ActivityLogDialog> { { x => x.Row, row } };
            var options = new DialogOptions { MaxWidth = MaxWidth.Large, FullWidth = true, CloseOnEscapeKey = true };
            await DialogService.ShowAsync<ActivityLogDialog>("Activity detail", parameters, options);
        }
    }
}