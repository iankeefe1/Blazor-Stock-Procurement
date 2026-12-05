using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.Admin.Interface
{
    public interface IRoleService
    {
        Task<List<RoleDto>> GetAllAsync();
        Task<PagedResult<RoleDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<RoleDto?> GetByIdAsync(int id);
        Task<RoleDto> CreateAsync(RoleDto dto);
        Task UpdateAsync(int id, RoleDto dto);
        Task DeleteAsync(int id);
    }
}