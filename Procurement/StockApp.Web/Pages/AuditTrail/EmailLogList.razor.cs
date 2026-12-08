using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Services.Admin.Interface;
using StockApp.Web.Services.AuditTrail.Interface;

namespace StockApp.Web.Pages.AuditTrail
{
    public partial class EmailLogList
    {
        [Inject] private IEmailLogService EmailLogService { get; set; } = default!;

        private MudTable<EmailLogDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fTime = new(ColumnFilterType.Date);
        private readonly ColumnFilterState fTo = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fSubject = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fPurpose = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fStatus = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fError = new(ColumnFilterType.Text);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fTime.IsActive) yield return (fTime, fTime.Describe("Time"));
                if (fTo.IsActive) yield return (fTo, fTo.Describe("To"));
                if (fSubject.IsActive) yield return (fSubject, fSubject.Describe("Subject"));
                if (fPurpose.IsActive) yield return (fPurpose, fPurpose.Describe("Purpose"));
                if (fStatus.IsActive) yield return (fStatus, fStatus.Describe("Status"));
                if (fError.IsActive) yield return (fError, fError.Describe("Error"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        // Times are stored in UTC; show them in the browser's time zone.
        private static string Local(DateTime utc) =>
            DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

        private static Color StatusColor(string status) => status switch
        {
            "Sent" => Color.Success,
            "Failed" => Color.Error,
            "Not configured" => Color.Warning,
            _ => Color.Default,
        };

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("createdAt", fTime), ("toAddress", fTo), ("subject", fSubject),
                ("purpose", fPurpose), ("status", fStatus), ("errorMessage", fError),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<EmailLogDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await EmailLogService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<EmailLogDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<EmailLogDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load the email log.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<EmailLogDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fTime, fTo, fSubject, fPurpose, fStatus, fError }) f.Clear();
            await OnFilterChanged();
        }
    }
}