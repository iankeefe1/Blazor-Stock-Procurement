using StockApp.Shared.Dtos;
using StockApp.Shared.Dtos.Query;

namespace StockApp.Web.Services.MasterData.Interface
{
    /// <summary>A product picture as downloaded from the API.</summary>
    public record ItemImageData(byte[] Data, string ContentType);

    public interface IItemService
    {
        Task<List<ItemDto>> GetAllAsync();
        Task<PagedResult<ItemDto>> SearchAsync(PagedRequest request, CancellationToken ct = default);
        Task<ItemDto?> GetByIdAsync(int id);
        Task<ItemDto> CreateAsync(ItemDto dto);
        Task UpdateAsync(int id, ItemDto dto);
        Task DeleteAsync(int id);

        Task<ItemImageData?> GetImageAsync(int id);
        Task UploadImageAsync(int id, byte[] data, string fileName, string contentType);
        Task DeleteImageAsync(int id);
    }
}