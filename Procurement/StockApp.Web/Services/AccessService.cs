using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Services
{
    /// <summary>
    /// What the signed-in user may open. Loaded once after sign-in (and again when a menu changes),
    /// used by the sidebar and by the page guard in MainLayout.
    /// </summary>
    public class AccessService
    {
        // Pages every signed-in user can open.
        private static readonly string[] AlwaysAllowed = ["", "dashboard", "access-denied"];

        private readonly HttpClient _http;
        private readonly IMenuService _menus;

        private List<MenuDto> _all = [];
        private List<MenuDto> _mine = [];

        public AccessService(HttpClient http, IMenuService menus)
        {
            _http = http;
            _menus = menus;
            _menus.Changed += () => _ = ReloadAsync();
        }

        /// <summary>True after a successful load. While false nothing is blocked in the UI (the API still checks).</summary>
        public bool Loaded { get; private set; }

        /// <summary>Menus (IsMenu) the user can open, in sidebar order.</summary>
        public IReadOnlyList<MenuDto> Menus => _mine;

        public event Action? Changed;

        public async Task LoadAsync(bool force = false)
        {
            if (Loaded && !force) return;
            try
            {
                _all = await _menus.GetAllAsync();
                _mine = await _http.GetFromJsonAsync<List<MenuDto>>("api/role-menus/my-menus") ?? [];
                Loaded = true;
            }
            catch (Exception)
            {
                Loaded = false;      // network problem or not signed in: try again on the next page load
            }
            Changed?.Invoke();
        }

        private Task ReloadAsync() => LoadAsync(force: true);

        /// <summary>Call on sign-out so the next user does not see the previous user's menus.</summary>
        public void Reset()
        {
            Loaded = false;
            _all = [];
            _mine = [];
        }

        /// <summary>Path = relative address, e.g. "master/product/add". Query string and slashes are ignored.</summary>
        public bool IsAllowed(string path)
        {
            if (!Loaded) return true;

            path = Normalize(path);
            if (AlwaysAllowed.Contains(path, StringComparer.OrdinalIgnoreCase)) return true;

            // A page that no menu covers (e.g. not-found) is not controlled by Role Menu.
            if (!_all.Any(m => Covers(m.Path, path))) return true;

            // A granted menu also opens its sub pages (master/product -> master/product/add).
            return _mine.Any(m => Covers(m.Path, path));
        }

        private static bool Covers(string menuPath, string path) =>
            path.Equals(menuPath, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(menuPath + "/", StringComparison.OrdinalIgnoreCase);

        private static string Normalize(string path)
        {
            var i = path.IndexOfAny(['?', '#']);
            if (i >= 0) path = path[..i];
            return path.Trim('/');
        }
    }
}