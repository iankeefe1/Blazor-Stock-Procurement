namespace StockApp.Data.Entities
{
    /// <summary>A one-time password reset link. Only the hash of the token is stored.</summary>
    public class PasswordResetToken
    {
        public long Id { get; set; }
        public int UserAuthId { get; set; }
        public UserAuth UserAuth { get; set; } = null!;
        public string TokenHash { get; set; } = "";       // SHA-256, 64 hex characters
        public DateTime ExpiresAt { get; set; }           // UTC
        public DateTime? UsedAt { get; set; }             // UTC
        public string? IpAddress { get; set; }
        public DateTime CreatedAt { get; set; }           // UTC
    }
}