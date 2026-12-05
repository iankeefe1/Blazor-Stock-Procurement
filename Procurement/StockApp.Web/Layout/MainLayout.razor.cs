using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Routing;
using MudBlazor;
using StockApp.Web.Services;
using StockApp.Web.Services.Auth;

namespace StockApp.Web.Layout
{
    public partial class MainLayout : IDisposable
    {
        [Inject] private NavigationManager Nav { get; set; } = default!;
        [Inject] private AuthenticationStateProvider AuthProvider { get; set; } = default!;
        [Inject] private AuthService Auth { get; set; } = default!;
        [Inject] private AccessService Access { get; set; } = default!;

        private bool _isDarkMode = true;
        private bool _menuOpen = true;
        private bool _profileOpen;

        private record UserInfo(string Name, string Role, string Username)
        {
            public string Initials =>
                string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0])));
        }

        private record MenuItemInfo(string Label, string Href);
        private record MenuGroup(string Title, string Icon, string Prefix, MenuItemInfo[] Items);

        private UserInfo CurrentUser { get; set; } = new("", "", "");

        // The sidebar comes from the Menus table, filtered by what the signed-in user's role may open.
        // New pages and renamed pages appear automatically; only the group icons live here.
        private MenuGroup[] Groups { get; set; } = [];

        private static readonly Dictionary<string, string> GroupIcons = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Master Data"] = Icons.Material.Filled.Storage,
            ["Transactions"] = Icons.Material.Filled.SwapHoriz,
            ["Reports"] = Icons.Material.Filled.Assessment,
            ["Administration"] = Icons.Material.Filled.AdminPanelSettings,
            ["Audit Trail"] = Icons.Material.Filled.History,
        };

        private string CurrentPath => Nav.ToBaseRelativePath(Nav.Uri);
        private bool IsActive(string prefix) => CurrentPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

        protected override async Task OnInitializedAsync()
        {
            Nav.LocationChanged += OnLocationChanged;
            Access.Changed += OnAccessChanged;

            var user = (await AuthProvider.GetAuthenticationStateAsync()).User;
            if (user.Identity?.IsAuthenticated == true)
            {
                var userName = user.Identity.Name ?? "";
                CurrentUser = new UserInfo(
                    user.FindFirst("full_name")?.Value ?? userName,
                    string.Join(", ", user.FindAll("role").Select(c => c.Value)),
                    userName);

                await Access.LoadAsync();
                BuildGroups();
                Guard();
            }
        }

        private void BuildGroups()
        {
            Groups = Access.Menus
                .GroupBy(m => m.GroupName)
                .Select(g => new MenuGroup(
                    g.Key,
                    GroupIcons.GetValueOrDefault(g.Key, Icons.Material.Filled.Folder),
                    g.First().Path.Split('/')[0],
                    g.Select(m => new MenuItemInfo(m.Title, "/" + m.Path)).ToArray()))
                .ToArray();
        }

        /// <summary>Sends the user to the access denied page when their role may not open the current page.</summary>
        private void Guard()
        {
            if (!Access.IsAllowed(CurrentPath))
                Nav.NavigateTo("/access-denied", replace: true);
        }

        private void OnAccessChanged()
        {
            BuildGroups();
            InvokeAsync(() =>
            {
                Guard();
                StateHasChanged();
            });
        }

        private async Task SignOutAsync()
        {
            Access.Reset();
            await Auth.LogoutAsync();
            Nav.NavigateTo("/login");
        }

        private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
        {
            Guard();
            StateHasChanged();
        }

        public void Dispose()
        {
            Nav.LocationChanged -= OnLocationChanged;
            Access.Changed -= OnAccessChanged;
        }
    }
}