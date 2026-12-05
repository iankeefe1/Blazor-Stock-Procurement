using StockApp.Shared.Dtos;

namespace StockApp.Web.Services.Admin.Interface
{
    public interface IRoleMenuService
    {
        Task<RoleMenuDto?> GetByRoleAsync(int roleId);
        Task UpdateAsync(int roleId, RoleMenuDto dto);
    }
}