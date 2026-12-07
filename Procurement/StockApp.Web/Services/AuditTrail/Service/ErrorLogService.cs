using System.Net;
using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.AuditTrail.Interface;

namespace StockApp.Web.Services.AuditTrail.Service
{
    public class ErrorLogService(HttpClient http) : IErrorLogService
    {
        private const string Url = "api/error-logs";

        public async Task<PagedResult<ErrorLogDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<ErrorLogDto>>(ct) ?? new();
        }

        public async Task<ErrorLogDto?> GetByIdAsync(long id)
        {
            var response = await http.GetAsync($"{Url}/get-by-id/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<ErrorLogDto>();
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}