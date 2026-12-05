using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Components.Filters;
using StockApp.Web.Dialogs;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Pages.Admin
{
    public partial class RoleUserList
    {
        [Inject] private IRoleUserService RoleUserService { get; set; } = default!;
        [Inject] private IRoleService RoleService { get; set; } = default!;
        [Inject] private IDialogService DialogService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;

        private MudTable<RoleUserDto> table = default!;
        private List<RoleDto> roles = [];
        private int roleId;
        private bool loading = true;
        private string? error;
        private int totalCount;

        private readonly ColumnFilterState fNik = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fName = new(ColumnFilterType.Text);
        private readonly ColumnFilterState fPosition = new(ColumnFilterType.Text);

        private string RoleName => roles.FirstOrDefault(r => r.Id == roleId)?.Name ?? "";

        private IEnumerable<(ColumnFilterState State, string Text)> ActiveFilters
        {
            get
            {
                if (fNik.IsActive) yield return (fNik, fNik.Describe("NIK"));
                if (fName.IsActive) yield return (fName, fName.Describe("Name"));
                if (fPosition.IsActive) yield return (fPosition, fPosition.Describe("Position"));
            }
        }

        private bool AnyFilter => ActiveFilters.Any();

        private bool rolesLoaded;

        protected override async Task OnInitializedAsync()
        {
            try
            {
                roles = (await RoleService.GetAllAsync()).Where(r => r.IsActive).ToList();
                roleId = roles.FirstOrDefault()?.Id ?? 0;
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;
            }
            finally
            {
                rolesLoaded = true;
            }
        }

        private List<FilterCriterion> BuildFilters()
        {
            var list = new List<FilterCriterion>();
            foreach (var (field, state) in new[] { ("nik", fNik), ("name", fName), ("position", fPosition) })
            {
                var criterion = state.ToCriterion(field);
                if (criterion is not null) list.Add(criterion);
            }
            return list;
        }

        private async Task<TableData<RoleUserDto>> LoadServerData(TableState state, CancellationToken ct)
        {
            if (roleId == 0)
            {
                loading = false;
                totalCount = 0;
                return new TableData<RoleUserDto> { Items = [], TotalItems = 0 };
            }

            loading = true;
            error = null;
            try
            {
                var result = await RoleUserService.SearchAsync(roleId, new PagedRequest
                {
                    Page = state.Page + 1,
                    PageSize = state.PageSize,
                    Filters = BuildFilters(),
                }, ct);

                totalCount = result.TotalCount;
                return new TableData<RoleUserDto> { Items = result.Items, TotalItems = result.TotalCount };
            }
            catch (OperationCanceledException)
            {
                return new TableData<RoleUserDto> { Items = [], TotalItems = totalCount };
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
                error = "Failed to load users.";
            }
            finally
            {
                loading = false;
            }

            totalCount = 0;
            return new TableData<RoleUserDto> { Items = [], TotalItems = 0 };
        }

        private async Task OnRoleChanged(int id)
        {
            roleId = id;
            await OnFilterChanged();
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
            foreach (var f in new[] { fNik, fName, fPosition }) f.Clear();
            await OnFilterChanged();
        }

        private async Task OpenDialogAsync()
        {
            var parameters = new DialogParameters<RoleUserDialog>
            {
                { x => x.RoleId, roleId },
                { x => x.RoleName, RoleName },
            };
            var options = new DialogOptions { MaxWidth = MaxWidth.Small, FullWidth = true, CloseOnEscapeKey = true };

            var dialog = await DialogService.ShowAsync<RoleUserDialog>($"Add users to {RoleName}", parameters, options);
            var result = await dialog.Result;

            if (result is { Canceled: false })
            {
                Snackbar.Add("Users added.", Severity.Success);
                await table.ReloadServerData();
            }
        }

        private async Task RemoveAsync(RoleUserDto user)
        {
            var confirmed = await DialogService.ShowMessageBoxAsync(
                "Remove from role",
                $"{user.Nik} - {user.Name} will no longer have the role {user.RoleName}. " +
                "Without a role the user can only open the dashboard.",
                yesText: "Remove",
                cancelText: "Cancel");

            if (confirmed != true) return;

            try
            {
                await RoleUserService.DeleteAsync(user.Id);
                Snackbar.Add("User removed from the role.", Severity.Success);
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