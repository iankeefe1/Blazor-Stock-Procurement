using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Services.MasterData.Service
{
    public class ItemService(HttpClient http) : IItemService
    {
        private const string Url = "api/items";

        public async Task<List<ItemDto>> GetAllAsync() =>
            await http.GetFromJsonAsync<List<ItemDto>>($"{Url}/get-all") ?? [];

        public async Task<PagedResult<ItemDto>> SearchAsync(PagedRequest request, CancellationToken ct = default)
        {
            var response = await http.PostAsJsonAsync($"{Url}/search", request, ct);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<PagedResult<ItemDto>>(ct) ?? new();
        }

        public async Task<ItemDto?> GetByIdAsync(int id)
        {
            var response = await http.GetAsync($"{Url}/get-by-id/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<ItemDto>();
        }

        public async Task<ItemDto> CreateAsync(ItemDto dto)
        {
            var response = await http.PostAsJsonAsync($"{Url}/create", dto);
            await EnsureSuccessAsync(response);
            return await response.Content.ReadFromJsonAsync<ItemDto>() ?? dto;
        }

        public async Task UpdateAsync(int id, ItemDto dto)
        {
            var response = await http.PutAsJsonAsync($"{Url}/update/{id}", dto);
            await EnsureSuccessAsync(response);
        }

        public async Task DeleteAsync(int id)
        {
            var response = await http.DeleteAsync($"{Url}/delete/{id}");
            await EnsureSuccessAsync(response);
        }

        // ---- picture ----

        public async Task<ItemImageData?> GetImageAsync(int id)
        {
            var response = await http.GetAsync($"{Url}/get-image/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;

            await EnsureSuccessAsync(response);
            var data = await response.Content.ReadAsByteArrayAsync();
            var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
            return new ItemImageData(data, contentType);
        }

        public async Task UploadImageAsync(int id, byte[] data, string fileName, string contentType)
        {
            using var content = new MultipartFormDataContent();
            var file = new ByteArrayContent(data);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            content.Add(file, "file", fileName);

            var response = await http.PostAsync($"{Url}/upload-image/{id}", content);
            await EnsureSuccessAsync(response);
        }

        public async Task DeleteImageAsync(int id)
        {
            var response = await http.DeleteAsync($"{Url}/delete-image/{id}");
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