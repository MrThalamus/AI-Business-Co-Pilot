namespace Dordam.Infrastructure.Configuration;

public class SecurityOptions
{
    public const string SectionName = "Security";

    /// <summary>
    /// Base64 of at least 32 random bytes, and the one secret that has to be identical in every
    /// environment sharing a database.
    ///
    /// Page tokens are encrypted with a key derived from this. Set the same value locally and in
    /// the deployed environment and a token connected in one decrypts in the other, across
    /// restarts and redeploys, indefinitely. Change it and every stored token becomes unreadable
    /// and every seller has to reconnect their Page — so treat it as write-once.
    /// </summary>
    public string TokenEncryptionKey { get; set; } = string.Empty;
}
