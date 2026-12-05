using System.Net;
using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.Admin.Interface;

namespace StockApp.Web.Services.Admin.Service
{
    public class RoleMenuService(HttpClient http) : IRoleMenuService
    {
        private const string Url = "api/role-menus";

        public async Task<RoleMenuDto?> GetByRoleAsync(int roleId)
        {
            var response = await http.GetAsync($"{Url}/get-by-role/{roleId}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<RoleMenuDto>();
        }

        public async Task UpdateAsync(int roleId, RoleMenuDto dto)
        {
            var response = await http.PutAsJsonAsync($"{Url}/update/{roleId}", dto);
            await EnsureSuccessAsync(response);
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException(await ApiError.ReadAsync(response));
        }
    }
}