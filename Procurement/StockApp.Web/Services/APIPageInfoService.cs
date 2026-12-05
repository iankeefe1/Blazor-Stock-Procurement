using StockApp.Shared.Dtos;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Services
{
    /// <summary>Page header texts read from the Menus table (edit them on the Menu page). Replaces the static PageInfoService.</summary>
    public class ApiPageInfoService : IPageInfoService
    {
        private readonly IMenuService _menus;
        private Dictionary<string, PageInfoDto>? _cache;

        public ApiPageInfoService(IMenuService menus)
        {
            _menus = menus;
            _menus.Changed += () => _cache = null;
        }

        // Never null: PageHeader needs an entry for every key.
        private static PageInfoDto Fallback(string key) =>
            new() { Key = key, Title = key.Split('/').Last(), Description = "", Icon = "" };

        public async Task<PageInfoDto?> GetAsync(string key)
        {
            if (_cache is null)
            {
                try
                {
                    var all = await _menus.GetAllAsync();
                    _cache = all.ToDictionary(
                        m => m.Path,
                        m => new PageInfoDto { Key = m.Path, Title = m.Title, Description = m.Description ?? "", Icon = m.Icon ?? "" },
                        StringComparer.OrdinalIgnoreCase);
                }
                catch (Exception)
                {
                    return Fallback(key);     // not loaded (yet): the next page load tries again
                }
            }

            if (_cache.TryGetValue(key, out var info)) return info;

            // Add/edit pages have no row of their own: "master/product/add" -> "Add " + title of "master/product".
            var slash = key.LastIndexOf('/');
            if (slash > 0)
            {
                var action = key[(slash + 1)..];
                if ((action is "add" or "edit") && _cache.TryGetValue(key[..slash], out var parent))
                {
                    var add = action == "add";
                    return new PageInfoDto
                    {
                        Key = key,
                        Title = (add ? "Add " : "Edit ") + parent.Title,
                        Description = add ? "Fill in the data, then save." : "Change the data, then save.",
                        Icon = parent.Icon,
                    };
                }
            }

            return Fallback(key);
        }
    }
}