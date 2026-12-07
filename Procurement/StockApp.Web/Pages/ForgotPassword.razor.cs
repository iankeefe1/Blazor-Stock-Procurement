using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using StockApp.Web.Services;

namespace StockApp.Web.Pages
{
    public partial class ForgotPassword
    {
        [Inject] private IPasswordResetService Reset { get; set; } = default!;
        [Inject] private NavigationManager Nav { get; set; } = default!;

        private string identifier = "";
        private string? error;
        private bool loading;
        private bool sent;

        private async Task OnKeyDown(KeyboardEventArgs e)
        {
            if (e.Key == "Enter") await SendAsync();
        }

        private async Task SendAsync()
        {
            if (loading) return;

            if (string.IsNullOrWhiteSpace(identifier))
            {
                error = "Enter your username or email.";
                return;
            }

            loading = true;
            error = null;
            try
            {
                await Reset.RequestAsync(identifier.Trim());
                sent = true;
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
        }

        private void BackToLogin() => Nav.NavigateTo("login");
    }
}