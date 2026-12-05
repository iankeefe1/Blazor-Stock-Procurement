using Microsoft.AspNetCore.Components;
using MudBlazor;
using StockApp.Shared.Dtos;
using StockApp.Web.Services;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Pages.Admin
{
    public partial class RoleMenuList
    {
        [Inject] private IRoleService RoleService { get; set; } = default!;
        [Inject] private IMenuService MenuService { get; set; } = default!;
        [Inject] private IRoleMenuService RoleMenuService { get; set; } = default!;
        [Inject] private AccessService Access { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;

        private List<RoleDto> roles = [];
        private List<MenuDto> menus = [];          // only real menus (IsMenu), in sidebar order
        private HashSet<int> selected = [];
        private int roleId;
        private bool isAdministrator;
        private bool loaded;
        private bool dirty;
        private bool saving;
        private string? error;

        private IEnumerable<IGrouping<string, MenuDto>> Groups => menus.GroupBy(m => m.GroupName);

        protected override async Task OnInitializedAsync()
        {
            try
            {
                roles = (await RoleService.GetAllAsync()).Where(r => r.IsActive).ToList();
                menus = (await MenuService.GetAllAsync()).Where(m => m.IsMenu).OrderBy(m => m.SortOrder).ToList();
                roleId = roles.FirstOrDefault()?.Id ?? 0;
                await LoadRoleAsync();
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
                loaded = true;
            }
        }

        private async Task LoadRoleAsync()
        {
            selected = [];
            isAdministrator = false;
            dirty = false;
            if (roleId == 0) return;

            var access = await RoleMenuService.GetByRoleAsync(roleId);
            if (access is null) return;

            isAdministrator = access.IsAdministrator;
            selected = access.MenuIds.ToHashSet();
        }

        private async Task OnRoleChanged(int id)
        {
            roleId = id;
            await ReloadAsync();
        }

        private async Task ReloadAsync()
        {
            error = null;
            try
            {
                await LoadRoleAsync();
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;
            }
        }

        private bool GroupAll(IGrouping<string, MenuDto> group) => group.All(m => selected.Contains(m.Id));

        private void Toggle(int menuId, bool on)
        {
            if (on) selected.Add(menuId); else selected.Remove(menuId);
            dirty = true;
        }

        private void ToggleGroup(IGrouping<string, MenuDto> group, bool on)
        {
            foreach (var m in group)
            {
                if (on) selected.Add(m.Id); else selected.Remove(m.Id);
            }
            dirty = true;
        }

        private async Task SaveAsync()
        {
            if (saving || isAdministrator) return;

            saving = true;
            error = null;
            try
            {
                await RoleMenuService.UpdateAsync(roleId, new RoleMenuDto { RoleId = roleId, MenuIds = selected.ToList() });
                dirty = false;
                Snackbar.Add("Menus saved.", Severity.Success);
                await Access.LoadAsync(force: true);       // in case it is the role of the signed-in user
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
                saving = false;
            }
        }
    }
}