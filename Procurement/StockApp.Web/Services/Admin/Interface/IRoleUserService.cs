using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.Admin.Interface
{
    public interface IRoleUserService
    {
        Task<PagedResult<RoleUserDto>> SearchAsync(int roleId, PagedRequest request, CancellationToken ct = default);
        Task<List<RoleUserDto>> GetAssignableAsync(int roleId);
        Task CreateAsync(RoleUserCreateDto dto);
        Task DeleteAsync(int id);
    }
}