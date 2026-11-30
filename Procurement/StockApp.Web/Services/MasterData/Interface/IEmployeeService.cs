using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.MasterData.Interface
{
    public interface IEmployeeService
    {
        Task<PagedResult<EmployeeDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<EmployeeDto?> GetByIdAsync(int id);
        Task<EmployeeDto> CreateAsync(EmployeeDto dto);
        Task UpdateAsync(int id, EmployeeDto dto);
        Task DeleteAsync(int id);
    }
}