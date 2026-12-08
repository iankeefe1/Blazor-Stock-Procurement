using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.AuditTrail.Interface;

namespace StockApp.Web.Services.AuditTrail.Service
{
    public class EmailLogService(HttpClient http) : IEmailLogService
    {
        public async Task<PagedResult<EmailLogDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync("api/email-logs/search", request, ct);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));

            return await response.Content.ReadFromJsonAsync<PagedResult<EmailLogDto>>(ct) ?? new();
        }
    }
}