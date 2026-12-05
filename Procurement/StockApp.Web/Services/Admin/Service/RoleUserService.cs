using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Services.Admin.Service
{
    public class RoleUserService(HttpClient http) : IRoleUserService
    {
        private const string Url = "api/role-users";

        public async Task<PagedResult<RoleUserDto>> SearchAsync(int roleId, PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search/{roleId}", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<RoleUserDto>>(ct) ?? new();
        }

        public async Task<List<RoleUserDto>> GetAssignableAsync(int roleId) =>
            await http.GetFromJsonAsync<List<RoleUserDto>>($"{Url}/get-assignable/{roleId}") ?? [];

        public async Task CreateAsync(RoleUserCreateDto dto)
        {
            var response = await http.PostAsJsonAsync($"{Url}/create", dto);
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