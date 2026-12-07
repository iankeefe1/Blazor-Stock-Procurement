using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Services.Admin.Interface;
using StockApp.Web.Services.AuditTrail.Interface;

namespace StockApp.Web.Pages.AuditTrail
{
    public partial class LoginLogList
    {
        [Inject] private ILoginLogService LoginLogService { get; set; } = default!;

        private MudTable<LoginLogDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fTime = new(ColumnFilterType.Date);
        private readonly ColumnFilterState fUser = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fSuccess = new(ColumnFilterType.Bool);
        private readonly ColumnFilterState fReason = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fIp = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fAgent = new(ColumnFilterType.Text);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fTime.IsActive) yield return (fTime, fTime.Describe("Time"));
                if (fUser.IsActive) yield return (fUser, fUser.Describe("User"));
                if (fSuccess.IsActive) yield return (fSuccess, fSuccess.Describe("Result", "Success", "Failed"));
                if (fReason.IsActive) yield return (fReason, fReason.Describe("Reason"));
                if (fIp.IsActive) yield return (fIp, fIp.Describe("IP"));
                if (fAgent.IsActive) yield return (fAgent, fAgent.Describe("Browser"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        // Times are stored in UTC; show them in the browser's time zone.
        private static string Local(DateTime utc) =>
            DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

        // Short name for the User-Agent header; the full text is in the tooltip.
        private static string Browser(string? agent)
        {
            if (string.IsNullOrWhiteSpace(agent)) return "-";
            var name = agent.Contains("Edg/") ? "Edge"
                : agent.Contains("OPR/") ? "Opera"
                : agent.Contains("Chrome/") ? "Chrome"
                : agent.Contains("Firefox/") ? "Firefox"
                : agent.Contains("Safari/") ? "Safari"
                : "Other";
            var os = agent.Contains("Windows") ? "Windows"
                : agent.Contains("Android") ? "Android"
                : agent.Contains("iPhone") || agent.Contains("iPad") ? "iOS"
                : agent.Contains("Mac OS") ? "macOS"
                : agent.Contains("Linux") ? "Linux"
                : "";
            return os.Length == 0 ? name : $"{name} / {os}";
        }

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("createdAt", fTime), ("userName", fUser), ("success", fSuccess),
                ("failReason", fReason), ("ipAddress", fIp), ("userAgent", fAgent),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<LoginLogDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await LoginLogService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<LoginLogDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<LoginLogDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load the login log.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<LoginLogDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fTime, fUser, fSuccess, fReason, fIp, fAgent }) f.Clear();
            await OnFilterChanged();
        }
    }
}