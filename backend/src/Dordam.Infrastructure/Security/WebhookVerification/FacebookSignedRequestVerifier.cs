using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Dordam.Infrastructure.Security.WebhookVerification;

/// <summary>
/// Verifies and decodes Facebook's <c>signed_request</c> format — a different protocol from
/// <see cref="MetaWebhookSignatureVerifier"/>'s <c>X-Hub-Signature-256</c> header, used for the
/// deauthorize and data-deletion callbacks rather than the webhook event stream. The signature
/// covers the payload itself, base64url-encoded: <c>{sig}.{payload}</c>. There is no separate
/// header to check — the string either verifies against the app secret or it does not.
///
/// Pure crypto and parsing, no I/O — same shape as <see cref="MetaWebhookSignatureVerifier"/>.
/// </summary>
public static class FacebookSignedRequestVerifier
{
    /// <summary>
    /// Null on any failure — a malformed string, a signature that does not verify, or an
    /// algorithm other than the one this format specifies. The caller has one thing to do with
    /// any of those: refuse the request, so they are deliberately not distinguished.
    /// </summary>
    public static SignedRequestPayload? TryParse(string? signedRequest, string appSecret)
    {
        if (string.IsNullOrEmpty(signedRequest))
        {
            return null;
        }

        var parts = signedRequest.Split('.', 2);

        if (parts.Length != 2)
        {
            return null;
        }

        byte[] signature;
        byte[] payloadBytes;

        try
        {
            signature = Base64UrlDecode(parts[0]);
            payloadBytes = Base64UrlDecode(parts[1]);
        }
        catch (FormatException)
        {
            return null;
        }

        // The signature covers the still-encoded payload substring, not the decoded JSON bytes —
        // this is the one detail every reimplementation of this format gets wrong on the first
        // pass, this one included. Facebook's own reference parser signs $payload (the base64url
        // text) with hash_hmac, never json_decode($payload) first.
        var expectedSignature = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(appSecret), Encoding.UTF8.GetBytes(parts[1]));

        if (signature.Length != expectedSignature.Length
            || !CryptographicOperations.FixedTimeEquals(signature, expectedSignature))
        {
            return null;
        }

        SignedRequestPayload? payload;

        try
        {
            payload = System.Text.Json.JsonSerializer.Deserialize<SignedRequestPayload>(payloadBytes);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }

        // The one algorithm this format defines. A payload naming anything else is not something
        // this method computed a signature for, so accepting it would mean trusting an algorithm
        // never actually checked above.
        if (payload is null
            || !string.Equals(payload.Algorithm, "HMAC-SHA256", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return payload;
    }

    private static byte[] Base64UrlDecode(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');

        padded = (padded.Length % 4) switch
        {
            2 => padded + "==",
            3 => padded + "=",
            0 => padded,
            _ => throw new FormatException("Invalid base64url length."),
        };

        return Convert.FromBase64String(padded);
    }
}

public class SignedRequestPayload
{
    [JsonPropertyName("algorithm")]
    public string Algorithm { get; set; } = null!;

    [JsonPropertyName("issued_at")]
    public long IssuedAt { get; set; }

    [JsonPropertyName("user_id")]
    public string? UserId { get; set; }
}
