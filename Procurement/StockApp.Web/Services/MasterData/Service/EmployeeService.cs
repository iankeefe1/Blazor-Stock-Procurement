using System.Net;
using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Services.MasterData.Service
{
    public class EmployeeService(HttpClient http) : IEmployeeService
    {
        private const string Url = "api/employees";

        public async Task<PagedResult<EmployeeDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<EmployeeDto>>(ct) ?? new();
        }

        public async Task<EmployeeDto?> GetByIdAsync(int id)
        {
            var response = await http.GetAsync($"{Url}/get-by-id/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<EmployeeDto>();
        }

        public async Task<EmployeeDto> CreateAsync(EmployeeDto dto)
        {
            var response = await http.PostAsJsonAsync($"{Url}/create", dto);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<EmployeeDto>() ?? dto;
        }

        public async Task UpdateAsync(int id, EmployeeDto dto)
        {
            var response = await http.PutAsJsonAsync($"{Url}/update/{id}", dto);
            await EnsureSuccessAsync(response);
        }

        public async Task DeleteAsync(int id)
        {
            var response = await http.DeleteAsync($"{Url}/delete/{id}");
            await EnsureSuccessAsync(response);
        }

        // Kesalahan dari API (mis. 409 NIK sudah dipakai) dilempar sebagai pesan yang siap ditampilkan.
        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}