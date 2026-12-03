using System.Net;
using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Services.Admin.Service
{
    public class AppParameterService(HttpClient http) : IAppParameterService
    {
        private const string Url = "api/app-parameters";

        public async Task<List<AppParameterValueDto>> GetValuesAsync(string code) =>
    await http.GetFromJsonAsync<List<AppParameterValueDto>>($"{Url}/get-values/{Uri.EscapeDataString(code)}") ?? [];

        public async Task<PagedResult<AppParameterDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<AppParameterDto>>(ct) ?? new();
        }

        public async Task<AppParameterDto?> GetByIdAsync(int id)
        {
            var response = await http.GetAsync($"{Url}/get-by-id/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<AppParameterDto>();
        }

        public async Task<AppParameterDto> CreateAsync(AppParameterDto dto)
        {
            var response = await http.PostAsJsonAsync($"{Url}/create", dto);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<AppParameterDto>() ?? dto;
        }

        public async Task UpdateAsync(int id, AppParameterDto dto)
        {
            var response = await http.PutAsJsonAsync($"{Url}/update/{id}", dto);
            await EnsureSuccessAsync(response);
        }

        public async Task DeleteAsync(int id)
        {
            var response = await http.DeleteAsync($"{Url}/delete/{id}");
            await EnsureSuccessAsync(response);
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}