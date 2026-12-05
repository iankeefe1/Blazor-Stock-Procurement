using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.Admin.Interface
{
    public interface IMenuService
    {
        /// <summary>Raised after a menu was changed, so cached page titles and the sidebar can reload.</summary>
        event Action? Changed;

        Task<List<MenuDto>> GetAllAsync();
        Task<PagedResult<MenuDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<MenuDto?> GetByIdAsync(int id);

        /// <summary>Only the page name and description are changed.</summary>
        Task UpdateAsync(int id, MenuDto dto);
    }
}