using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.AuditTrail.Interface
{
    public interface ILoginLogService
    {
        Task<PagedResult<LoginLogDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
    }
}