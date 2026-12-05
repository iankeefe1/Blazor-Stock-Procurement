using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Pages.MasterData
{
    public partial class AppParametersList
    {
        [Inject] private IAppParameterService ParameterService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;
        [Inject] private NavigationManager Nav { get; set; } = default!;

        private MudTable<AppParameterDto> table = default!;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fCode = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fName = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fEditable = new(ColumnFilterType.Bool);
        private readonly ColumnFilterState fAddable = new(ColumnFilterType.Bool);
        private readonly ColumnFilterState fEditableChild = new(ColumnFilterType.Bool);
        private readonly ColumnFilterState fActive = new(ColumnFilterType.Bool);

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fCode.IsActive) yield return (fCode, fCode.Describe("Kode"));
                if (fName.IsActive) yield return (fName, fName.Describe("Nama"));
                if (fEditable.IsActive) yield return (fEditable, fEditable.Describe("Dapat diubah", "Ya", "Tidak"));
                if (fAddable.IsActive) yield return (fAddable, fAddable.Describe("Dapat ditambah", "Ya", "Tidak"));
                if (fEditableChild.IsActive) yield return (fEditableChild, fEditableChild.Describe("Nilai dapat diubah", "Ya", "Tidak"));
                if (fActive.IsActive) yield return (fActive, fActive.Describe("Status", "Aktif", "Nonaktif"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[]
            {
                ("code", fCode), ("name", fName), ("isEditable", fEditable), ("isAddable", fAddable), ("isEditableChild", fEditableChild), ("isActive", fActive),
            })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<AppParameterDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            loading = true;
            error = null;
            try
            {
                var result = await ParameterService.SearchAsync(new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<AppParameterDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<AppParameterDto> { Items = [], TotalItems = totalCount };
            }
            catch (HttpRequestException)
            {
                error = "Tidak dapat terhubung ke server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;
            }
            catch (Exception)
            {
                error = "Gagal memuat data parameter.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<AppParameterDto> { Items = [], TotalItems = 0 };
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
            foreach (var f in new[] { fCode, fName, fEditable, fAddable, fEditableChild, fActive }) f.Clear();
            await OnFilterChanged();
        }

        private void GoToAdd() => Nav.NavigateTo("/master/applicationparameter/add");
        private void GoToEdit(AppParameterDto p) => Nav.NavigateTo($"/master/applicationparameter/edit/{IdCodec.Encode(p.Id)}");

        private async Task DeleteAsync(AppParameterDto p)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                "Nonaktifkan parameter",
                $"Parameter {p.Code} akan dinonaktifkan. Data tetap tersimpan dan bisa diaktifkan lagi lewat tombol Ubah.",
                yesText: "Nonaktifkan",
                cancelText: "Batal");

            if (confirmed != true) return;

            try
            {
                await ParameterService.DeleteAsync(p.Id);
                Snackbar.Add("Parameter dinonaktifkan.", Severity.Success);
                await table.ReloadServerData();
            }
            catch (HttpRequestException)
            {
                Snackbar.Add("Tidak dapat terhubung ke server.", Severity.Error);
            }
            catch (InvalidOperationException ex)
            {
                Snackbar.Add(ex.Message, Severity.Error);
            }
        }
    }
}