using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Dordam.Infrastructure.Security.WebhookVerification;

/// <summary>
/// Verifies Meta's <c>X-Hub-Signature-256</c> header: an HMAC-SHA256 of the raw request body,
/// keyed by the app secret. This is what stops a spoofed webhook delivery from being trusted —
/// the concept note names it explicitly as a security requirement.
///
/// Pure crypto, no I/O — same shape as <c>GraphAppSecretProof</c>, no DI port needed for either.
/// </summary>
public static class MetaWebhookSignatureVerifier
{
    private const string Prefix = "sha256=";

    /// <param name="rawBody">
    /// The exact bytes as received, before any JSON deserialization. Verifying a re-serialized
    /// body would pass for a payload Meta never actually sent, if serialization round-tripped it
    /// differently in any way.
    /// </param>
    public static bool Verify(ReadOnlySpan<byte> rawBody, string? signatureHeader, string appSecret)
    {
        if (string.IsNullOrEmpty(signatureHeader)
            || !signatureHeader.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var expectedHex = signatureHeader[Prefix.Length..];

        var computed = HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), rawBody);
        var computedHex = Convert.ToHexString(computed).ToLower(CultureInfo.InvariantCulture);

        if (expectedHex.Length != computedHex.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expectedHex), Encoding.ASCII.GetBytes(computedHex));
    }
}
