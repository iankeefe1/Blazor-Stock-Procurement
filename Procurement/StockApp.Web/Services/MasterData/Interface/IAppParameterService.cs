using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.Admin.Interface
{
    public interface IAppParameterService
    {
        Task<PagedResult<AppParameterDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<AppParameterDto?> GetByIdAsync(int id);
        Task<AppParameterDto> CreateAsync(AppParameterDto dto);
        Task UpdateAsync(int id, AppParameterDto dto);
        Task DeleteAsync(int id);

        Task<List<AppParameterValueDto>> GetValuesAsync(string code);
    }
}