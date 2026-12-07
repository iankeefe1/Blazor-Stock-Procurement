using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.AuditTrail.Interface
{
    public interface IErrorLogService
    {
        Task<PagedResult<ErrorLogDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<ErrorLogDto?> GetByIdAsync(long id);
    }
}