namespace StockApp.Shared.Dtos.Auth
{
    public class ForgotPasswordRequest
    {
        /// <summary>The username or the email address of the employee.</summary>
        public string Identifier { get; set; } = "";
    }

    public class ResetPasswordRequest
    {
        public string Token { get; set; } = "";
        public string NewPassword { get; set; } = "";
    }
}