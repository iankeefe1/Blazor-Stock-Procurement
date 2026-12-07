using System.Net.Http.Json;
using StockApp.Shared.Dtos.Auth;

namespace StockApp.Web.Services
{
    public class PasswordResetService(HttpClient http) : IPasswordResetService
    {
        public async Task RequestAsync(string identifier)
        {
            var response = await http.PostAsJsonAsync("api/auth/forgot-password", new ForgotPasswordRequest { Identifier = identifier });
            await EnsureSuccessAsync(response);
        }

        public async Task ResetAsync(string token, string newPassword)
        {
            var response = await http.PostAsJsonAsync("api/auth/reset-password",
                new ResetPasswordRequest { Token = token, NewPassword = newPassword });
            await EnsureSuccessAsync(response);
        }

        private sealed class ErrorBody { public string? Message { get; set; } }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode) return;

            var message = "The request failed. Try again.";
            try
            {
                var body = await response.Content.ReadFromJsonAsync<ErrorBody>();
                if (!string.IsNullOrWhiteSpace(body?.Message)) message = body.Message;
            }
            catch
            {
                // not JSON: keep the general message
            }
            throw new InvalidOperationException(message);
        }
    }
}