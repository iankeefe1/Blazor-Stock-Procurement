using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.AuditTrail.Interface;
using System.Net;
using System.Net.Http.Json;

namespace StockApp.Web.Services.AuditTrail.Service
{
    public class ActivityLogService(HttpClient http) : IActivityLogService
    {
        private const string Url = "api/activity-logs";

        public async Task<PagedResult<ActivityLogDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<ActivityLogDto>>(ct) ?? new();
        }

        public async Task<ActivityLogDto?> GetByIdAsync(long id)
        {
            var response = await http.GetAsync($"{Url}/get-by-id/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<ActivityLogDto>();
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}