using System.Security.Cryptography;
using System.Text;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dordam.Infrastructure.Security.TokenProtection;

/// <summary>
/// Encrypts Page access tokens with AES-GCM under a key supplied by configuration.
///
/// This replaces the previous Data Protection implementation for one reason: Data Protection keys
/// are generated per machine and stored on that machine's disk, so a token encrypted by the
/// deployed instance could not be decrypted locally, or after a redeploy onto a fresh container
/// filesystem. With one database shared between environments that meant a connected Page silently
/// became unusable — <c>Unprotect</c> returning null, callers reporting "reconnect your Page",
/// and reconnecting from one environment breaking the other. Keying from configuration makes the
/// ciphertext portable: same key, same database, any number of machines, indefinitely.
///
/// The key still does not live in the database, which is the property the original design was
/// protecting — a dump of the data alone yields nothing without the environment's secret.
///
/// The configured value is a master key. The key actually used is derived from it with HKDF and a
/// purpose label, so other purposes can derive their own non-interchangeable keys from the same
/// secret later, exactly as the Data Protection purpose strings did.
/// </summary>
public class ConfiguredKeyTokenProtector : ITokenProtector
{
    /// <summary>Distinct from any other derived purpose. See the class doc.</summary>
    private const string Purpose = "Dordam.PageAccessToken.v1";

    /// <summary>Lets a later format change be recognised rather than silently misparsed.</summary>
    private const byte Version = 1;

    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int MinimumMasterKeyBytes = 32;

    private readonly byte[] _key;
    private readonly ILogger<ConfiguredKeyTokenProtector> _logger;

    public ConfiguredKeyTokenProtector(
        IOptions<SecurityOptions> options,
        ILogger<ConfiguredKeyTokenProtector> logger)
    {
        _key = DeriveKey(options.Value.TokenEncryptionKey);
        _logger = logger;
    }

    /// <summary>
    /// Also called at startup so a missing or malformed key fails immediately and loudly. The
    /// alternative — discovering it on the first Graph call — is how the previous key mismatch
    /// stayed invisible: every token silently unreadable, every symptom pointing somewhere else.
    /// </summary>
    public static byte[] DeriveKey(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvalidOperationException(
                $"'{SecurityOptions.SectionName}:{nameof(SecurityOptions.TokenEncryptionKey)}' is " +
                "not configured. Generate one with: " +
                "openssl rand -base64 32 — and set the same value in every environment that " +
                "shares this database.");
        }

        byte[] master;

        try
        {
            master = Convert.FromBase64String(configured.Trim());
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(
                $"'{SecurityOptions.SectionName}:{nameof(SecurityOptions.TokenEncryptionKey)}' is " +
                "not valid base64.");
        }

        if (master.Length < MinimumMasterKeyBytes)
        {
            throw new InvalidOperationException(
                $"'{SecurityOptions.SectionName}:{nameof(SecurityOptions.TokenEncryptionKey)}' " +
                $"must decode to at least {MinimumMasterKeyBytes} bytes.");
        }

        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            master,
            outputLength: 32,
            salt: null,
            info: Encoding.UTF8.GetBytes(Purpose));
    }

    public string Protect(string plaintext)
    {
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];

        using (var aes = new AesGcm(_key, TagSize))
        {
            aes.Encrypt(nonce, plain, cipher, tag);
        }

        // version | nonce | tag | ciphertext
        var output = new byte[1 + NonceSize + TagSize + cipher.Length];
        output[0] = Version;
        nonce.CopyTo(output.AsSpan(1));
        tag.CopyTo(output.AsSpan(1 + NonceSize));
        cipher.CopyTo(output.AsSpan(1 + NonceSize + TagSize));

        return Convert.ToBase64String(output);
    }

    public string? Unprotect(string ciphertext)
    {
        try
        {
            var raw = Convert.FromBase64String(ciphertext);

            if (raw.Length < 1 + NonceSize + TagSize || raw[0] != Version)
            {
                // Also the path a token written by the old Data Protection scheme takes: it is not
                // this format, so it reads as undecryptable and the caller prompts a reconnect.
                _logger.LogWarning(
                    "A stored Page token is not in the expected format and cannot be decrypted.");

                return null;
            }

            var nonce = raw.AsSpan(1, NonceSize);
            var tag = raw.AsSpan(1 + NonceSize, TagSize);
            var cipher = raw.AsSpan(1 + NonceSize + TagSize);
            var plain = new byte[cipher.Length];

            using (var aes = new AesGcm(_key, TagSize))
            {
                aes.Decrypt(nonce, cipher, tag, plain);
            }

            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            // Never log the ciphertext itself. A failure here means the key changed or the row is
            // corrupt, and the caller's job is to prompt for a reconnect.
            _logger.LogWarning(ex, "A stored Page token could not be decrypted.");

            return null;
        }
    }
}
