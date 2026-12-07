namespace StockApp.Web.Services
{
    public interface IPasswordResetService
    {
        /// <summary>Asks for a reset link. The answer is always the same, whether the account exists or not.</summary>
        Task RequestAsync(string identifier);

        /// <summary>Sets the new password with the token from the email link.</summary>
        Task ResetAsync(string token, string newPassword);
    }
}