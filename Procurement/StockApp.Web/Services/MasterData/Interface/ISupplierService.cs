using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.MasterData.Interface
{
    public interface ISupplierService
    {
        Task<List<SupplierDto>> GetAllAsync();
        Task<PagedResult<SupplierDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<SupplierDto?> GetByIdAsync(int id);
        Task<SupplierDto> CreateAsync(SupplierDto dto);
        Task UpdateAsync(int id, SupplierDto dto);
        Task DeleteAsync(int id);
    }
}