using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.AuditTrail.Interface
{
    public interface IActivityLogService
    {
        Task<PagedResult<ActivityLogDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<ActivityLogDto?> GetByIdAsync(long id);
    }
}