using System.Net;
using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Services.Admin.Service
{
    public class MenuService(HttpClient http) : IMenuService
    {
        private const string Url = "api/menus";

        public event Action? Changed;

        public async Task<List<MenuDto>> GetAllAsync() =>
            await http.GetFromJsonAsync<List<MenuDto>>($"{Url}/get-all") ?? [];

        public async Task<PagedResult<MenuDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<MenuDto>>(ct) ?? new();
        }

        public async Task<MenuDto?> GetByIdAsync(int id)
        {
            var response = await http.GetAsync($"{Url}/get-by-id/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<MenuDto>();
        }

        public async Task UpdateAsync(int id, MenuDto dto)
        {
            var response = await http.PutAsJsonAsync($"{Url}/update/{id}", dto);
            await EnsureSuccessAsync(response);
            Changed?.Invoke();
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}