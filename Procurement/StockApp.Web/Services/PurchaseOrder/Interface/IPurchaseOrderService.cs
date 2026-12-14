using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.PurchaseOrder.Interface
{
    public interface IPurchaseOrderService
    {
        Task<PagedResult<PurchaseOrderDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<PurchaseOrderDto?> GetByIdAsync(int id);
        Task<PurchaseOrderDto> CreateAsync(PurchaseOrderDto dto);
        Task UpdateAsync(int id, PurchaseOrderDto dto);
        Task ApproveAsync(int id);
        Task CancelAsync(int id);
    }
}