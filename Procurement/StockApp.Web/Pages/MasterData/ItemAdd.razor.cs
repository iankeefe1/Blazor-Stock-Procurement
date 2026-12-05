using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using MudBlazor;
using StockApp.Shared;
using StockApp.Shared.Dtos;
using StockApp.Web.Services.Admin.Interface;
using StockApp.Web.Services.MasterData.Interface;

namespace StockApp.Web.Pages.MasterData
{
    public partial class ItemAdd
    {
        [Inject] private IItemService ItemService { get; set; } = default!;
        [Inject] private ICategoryService CategoryService { get; set; } = default!;
        [Inject] private IAppParameterService ParameterService { get; set; } = default!;
        [Inject] private ISnackbar Snackbar { get; set; } = default!;
        [Inject] private NavigationManager Nav { get; set; } = default!;

        /// <summary>Empty = add a new product, set = edit.</summary>
        [Parameter] public string? Token { get; set; }
        private int? Id => IdCodec.Decode(Token);

        private bool IsEdit => Token is not null;

        private const int DefaultMaxMb = 10;

        private ItemDto model = new();
        private int? categoryId;

        private List<CategoryDto> categories = [];
        private List<AppParameterValueDto> units = [];
        private int maxMb = DefaultMaxMb;

        private bool initialized;
        private int? loadedId;
        private bool loading;
        private bool saving;
        private bool notFound;

        private string? error, codeError, nameError, categoryError, unitError, minStockError;

        // ---- picture state ----
        private bool hadImage;                 // the saved product already has a picture
        private string? existingImageUri;      // data URI of the saved picture
        private bool imageLoading;
        private bool removeExisting;           // user clicked Remove on the saved picture
        private byte[]? newImageBytes;         // picture chosen in this session (not saved yet)
        private string? newImageType;
        private string? newImageName;
        private string? newImageUri;
        private string? imageError;

        private string? PreviewUri => newImageBytes is not null ? newImageUri
                                    : removeExisting ? null
                                    : existingImageUri;

        protected override async Task OnParametersSetAsync()
        {
            if (initialized && loadedId == Id) return;
            initialized = true;
            loadedId = Id;

            ResetState();

            loading = true;
            try
            {
                var allCategories = await CategoryService.GetAllAsync();
                units = await ParameterService.GetValuesAsync("UNIT");
                maxMb = await ReadMaxMbAsync();

                if (IsEdit)
                {
                    if (IsEdit && Id is null)          // invalid or tampered code
                    {
                        notFound = true;
                        return;
                    }


                    var found = await ItemService.GetByIdAsync(Id!.Value);
                    if (found is null)
                    {
                        notFound = true;
                        return;
                    }

                    model = found;
                    categoryId = found.CategoryId;
                    hadImage = found.HasImage;

                    // keep a value that is no longer in the unit list, so editing does not silently change it
                    if (!string.IsNullOrWhiteSpace(model.Unit) && units.All(u => u.Value != model.Unit))
                        units = [.. units, new AppParameterValueDto { Value = model.Unit, Label = "not in list" }];
                }
                else
                {
                    model = new ItemDto { IsActive = true, Unit = units.FirstOrDefault()?.Value ?? "" };
                }

                categories = allCategories
                    .Where(c => c.IsActive || c.Id == model.CategoryId)
                    .OrderBy(c => c.Name)
                    .ToList();
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;
            }
            finally
            {
                loading = false;
            }

            if (hadImage && !notFound && error is null)
                await LoadExistingImageAsync();
        }

        private void ResetState()
        {
            model = new ItemDto { IsActive = true };
            categoryId = null;
            error = codeError = nameError = categoryError = unitError = minStockError = imageError = null;
            notFound = false;
            hadImage = false;
            existingImageUri = null;
            removeExisting = false;
            newImageBytes = null;
            newImageType = newImageName = newImageUri = null;
        }

        private async Task<int> ReadMaxMbAsync()
        {
            try
            {
                var values = await ParameterService.GetValuesAsync("FILEMAX");
                return int.TryParse(values.FirstOrDefault()?.Value, out var mb) && mb > 0 ? mb : DefaultMaxMb;
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
            {
                return DefaultMaxMb;
            }
        }

        private async Task LoadExistingImageAsync()
        {
            imageLoading = true;
            try
            {
                var image = await ItemService.GetImageAsync(Id!.Value);
                existingImageUri = image is null ? null : ToDataUri(image.Data, image.ContentType);
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
            {
                imageError = "The saved picture could not be loaded.";
            }
            finally
            {
                imageLoading = false;
            }
        }

        private static string ToDataUri(byte[] data, string contentType) =>
            $"data:{contentType};base64,{Convert.ToBase64String(data)}";

        private static string UnitText(AppParameterValueDto u) =>
            string.IsNullOrWhiteSpace(u.Label) ? u.Value : $"{u.Value} - {u.Label}";

        // ---- picture handling ----

        private async Task OnFileSelected(IBrowserFile? file)
        {
            imageError = null;
            if (file is null) return;

            var ext = Path.GetExtension(file.Name).ToLowerInvariant();
            if (ext is not (".jpg" or ".jpeg" or ".png"))
            {
                imageError = "Only JPEG and PNG pictures are allowed.";
                return;
            }

            var maxBytes = maxMb * 1024L * 1024L;
            if (file.Size > maxBytes)
            {
                imageError = $"The picture is too large (maximum {maxMb} MB).";
                return;
            }

            try
            {
                await using var stream = file.OpenReadStream(maxAllowedSize: maxBytes);
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);

                newImageBytes = ms.ToArray();
                newImageType = ext == ".png" ? "image/png" : "image/jpeg";
                newImageName = file.Name;
                newImageUri = ToDataUri(newImageBytes, newImageType);
                removeExisting = false;
            }
            catch (IOException)
            {
                imageError = "The picture could not be read.";
            }
        }

        private void RemoveImage()
        {
            imageError = null;
            newImageBytes = null;
            newImageType = newImageName = newImageUri = null;
            if (hadImage) removeExisting = true;
        }

        // ---- save ----

        private async Task SaveAsync()
        {
            if (saving) return;
            error = null;

            codeError = !IsEdit && string.IsNullOrWhiteSpace(model.Code) ? "Code is required."
                      : !IsEdit && model.Code.Any(char.IsWhiteSpace) ? "Code cannot contain spaces."
                      : null;
            nameError = string.IsNullOrWhiteSpace(model.Name) ? "Name is required." : null;
            categoryError = categoryId is null or <= 0 ? "Category is required." : null;
            unitError = string.IsNullOrWhiteSpace(model.Unit) ? "Unit is required." : null;
            minStockError = model.MinStock < 0 ? "Minimum stock cannot be negative." : null;

            if (codeError is not null || nameError is not null || categoryError is not null
                || unitError is not null || minStockError is not null)
                return;

            saving = true;
            try
            {
                var dto = new ItemDto
                {
                    Id = Id ?? 0,
                    Code = model.Code.Trim(),
                    Name = model.Name.Trim(),
                    CategoryId = categoryId!.Value,
                    Unit = model.Unit.Trim(),
                    MinStock = model.MinStock,
                    Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                    IsActive = IsEdit ? model.IsActive : true,
                };

                int itemId;
                if (IsEdit)
                {
                    await ItemService.UpdateAsync(Id!.Value, dto);
                    itemId = Id.Value;
                }
                else
                {
                    var created = await ItemService.CreateAsync(dto);
                    itemId = created.Id;
                }

                // The picture goes in a second request. If it fails the product is still saved.
                string? imageProblem = null;
                try
                {
                    if (newImageBytes is not null)
                        await ItemService.UploadImageAsync(itemId, newImageBytes, newImageName ?? "picture", newImageType ?? "image/jpeg");
                    else if (removeExisting && hadImage)
                        await ItemService.DeleteImageAsync(itemId);
                }
                catch (HttpRequestException)
                {
                    imageProblem = "Cannot connect to the server.";
                }
                catch (InvalidOperationException ex)
                {
                    imageProblem = ex.Message;
                }

                if (imageProblem is not null)
                {
                    Snackbar.Add($"Product saved, but the picture failed: {imageProblem}", Severity.Warning);
                    if (!IsEdit) Nav.NavigateTo($"/master/product/edit/{IdCodec.Encode(itemId)}");   // retry the picture from the edit page
                    return;
                }

                Snackbar.Add(IsEdit ? "Changes saved." : "Product added.", Severity.Success);
                Nav.NavigateTo("/master/product");
            }
            catch (HttpRequestException)
            {
                error = "Cannot connect to the server.";
            }
            catch (InvalidOperationException ex)
            {
                error = ex.Message;      // e.g. code already in use (409), invalid unit (400)
            }
            finally
            {
                saving = false;
            }
        }

        private void Back() => Nav.NavigateTo("/master/product");
    }
}