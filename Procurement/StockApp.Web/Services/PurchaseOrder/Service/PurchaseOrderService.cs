using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.PurchaseOrder.Interface;
using System.Net;
using System.Net.Http.Json;

namespace StockApp.Web.Services.PurchaseOrder.Service
{
    public class PurchaseOrderService(HttpClient http) : IPurchaseOrderService
    {
        private const string Url = "api/purchase-orders";

        public async Task<PagedResult<PurchaseOrderDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<PurchaseOrderDto>>(ct) ?? new();
        }

        public async Task<PurchaseOrderDto?> GetByIdAsync(int id)
        {
            var response = await http.GetAsync($"{Url}/get-by-id/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PurchaseOrderDto>();
        }

        public async Task<PurchaseOrderDto> CreateAsync(PurchaseOrderDto dto)
        {
            var response = await http.PostAsJsonAsync($"{Url}/create", dto);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PurchaseOrderDto>() ?? dto;
        }

        public async Task UpdateAsync(int id, PurchaseOrderDto dto)
        {
            var response = await http.PutAsJsonAsync($"{Url}/update/{id}", dto);
            await EnsureSuccessAsync(response);
        }

        public async Task ApproveAsync(int id)
        {
            var response = await http.PostAsync($"{Url}/approve/{id}", null);
            await EnsureSuccessAsync(response);
        }

        public async Task CancelAsync(int id)
        {
            var response = await http.PostAsync($"{Url}/cancel/{id}", null);
            await EnsureSuccessAsync(response);
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}