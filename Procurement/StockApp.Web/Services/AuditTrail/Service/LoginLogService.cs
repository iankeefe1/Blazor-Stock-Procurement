using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.AuditTrail.Interface;
using System.Net.Http.Json;

namespace StockApp.Web.Services.AuditTrail.Service
{
    public class LoginLogService(HttpClient http) : ILoginLogService
    {
        public async Task<PagedResult<LoginLogDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync("api/login-logs/search", request, ct);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));

            return await response.Content.ReadFromJsonAsync<PagedResult<LoginLogDto>>(ct) ?? new();
        }
    }
}