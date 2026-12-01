using System.Net;
using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Services.MasterData.Service
{
    public class SupplierService(HttpClient http) : ISupplierService
    {
        private const string Url = "api/suppliers";

        public async Task<List<SupplierDto>> GetAllAsync() =>
            await http.GetFromJsonAsync<List<SupplierDto>>($"{Url}/get-all") ?? [];

        public async Task<PagedResult<SupplierDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<SupplierDto>>(ct) ?? new();
        }

        public async Task<SupplierDto?> GetByIdAsync(int id)
        {
            var response = await http.GetAsync($"{Url}/get-by-id/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<SupplierDto>();
        }

        public async Task<SupplierDto> CreateAsync(SupplierDto dto)
        {
            var response = await http.PostAsJsonAsync($"{Url}/create", dto);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<SupplierDto>() ?? dto;
        }

        public async Task UpdateAsync(int id, SupplierDto dto)
        {
            var response = await http.PutAsJsonAsync($"{Url}/update/{id}", dto);
            await EnsureSuccessAsync(response);
        }

        public async Task DeleteAsync(int id)
        {
            var response = await http.DeleteAsync($"{Url}/delete/{id}");
            await EnsureSuccessAsync(response);
        }

        // API errors (e.g. 409 code already in use) are thrown as ready-to-display messages.
        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}