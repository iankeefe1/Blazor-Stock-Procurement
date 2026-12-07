using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using StockApp.Web.Services;

namespace StockApp.Web.Pages
{
    public partial class ResetPassword
    {
        [Inject] private IPasswordResetService Reset { get; set; } = default!;
        [Inject] private NavigationManager Nav { get; set; } = default!;

        /// <summary>The token from the link in the email: /reset-password?token=...</summary>
        [SupplyParameterFromQuery(Name = "token")] public string? Token { get; set; }

        private string password = "";
        private string confirm = "";
        private bool showPassword;
        private string? error;
        private bool loading;
        private bool done;

        private void TogglePassword() => showPassword = !showPassword;

        private async Task OnKeyDown(KeyboardEventArgs e)
        {
            if (e.Key == "Enter") await SaveAsync();
        }

        private async Task SaveAsync()
        {
            if (loading || string.IsNullOrWhiteSpace(Token)) return;

            if (password.Length < 8)
            {
                error = "The password must be at least 8 characters.";
                return;
            }
            if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            {
                error = "The password must contain at least one letter and one number.";
                return;
            }
            if (password != confirm)
            {
                error = "The two passwords are not the same.";
                return;
            }

            loading = true;
            error = null;
            try
            {
                await Reset.ResetAsync(Token, password);
                done = true;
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

        private void GoLogin() => Nav.NavigateTo("login");
        private void GoForgot() => Nav.NavigateTo("forgot-password");
    }
}