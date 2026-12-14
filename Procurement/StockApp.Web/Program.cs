using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using StockApp.Web;
using StockApp.Web.Services;
using StockApp.Web.Services.Admin.Interface;
using StockApp.Web.Services.Admin.Service;
using StockApp.Web.Services.AuditTrail.Interface;
using StockApp.Web.Services.AuditTrail.Service;
using StockApp.Web.Services.Auth;
using StockApp.Web.Services.MasterData.Interface;
using StockApp.Web.Services.MasterData.Service;
using StockApp.Web.Services.PurchaseOrder.Interface;
using StockApp.Web.Services.PurchaseOrder.Service;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMudServices();

// Autentikasi
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<TokenStore>();
builder.Services.AddScoped<ApiAuthStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<ApiAuthStateProvider>());
builder.Services.AddScoped<AuthMessageHandler>();
builder.Services.AddSingleton<ILoggerProvider, ClientErrorLoggerProvider>();

// HttpClient ke API (otomatis membawa token)
builder.Services.AddScoped(sp =>
{
    var handler = sp.GetRequiredService<AuthMessageHandler>();
    handler.InnerHandler = new HttpClientHandler();
    var baseUrl = builder.Configuration["ApiBaseUrl"] ?? throw new InvalidOperationException("ApiBaseUrl belum diisi.");
    return new HttpClient(handler) { BaseAddress = new Uri(baseUrl) };
});

#region services scope
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IPageInfoService, ApiPageInfoService>();
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IWarehouseService, WarehouseService>();
builder.Services.AddScoped<IAppParameterService, AppParameterService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<IMenuService, MenuService>();
builder.Services.AddScoped<IRoleUserService, RoleUserService>();
builder.Services.AddScoped<IRoleMenuService, RoleMenuService>();
builder.Services.AddScoped<AccessService>();
builder.Services.AddScoped<IActivityLogService, ActivityLogService>();
builder.Services.AddScoped<IErrorLogService, ErrorLogService>();
builder.Services.AddScoped<ILoginLogService, LoginLogService>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddScoped<IEmailLogService, EmailLogService>();
builder.Services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
#endregion

await builder.Build().RunAsync();