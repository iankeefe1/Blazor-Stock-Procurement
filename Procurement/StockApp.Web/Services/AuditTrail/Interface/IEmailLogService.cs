using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.AuditTrail.Interface
{
    public interface IEmailLogService
    {
        Task<PagedResult<EmailLogDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
    }
}