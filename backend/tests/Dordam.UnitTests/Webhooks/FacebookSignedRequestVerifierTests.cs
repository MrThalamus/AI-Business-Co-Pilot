using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dordam.Infrastructure.Security.WebhookVerification;

namespace Dordam.UnitTests.Webhooks;

/// <summary>
/// Same spirit as MetaWebhookSignatureVerifierTests — the protection Meta's deauthorize/data
/// deletion callback relies on, and this is where that gets exercised, not at the controller.
/// </summary>
public class FacebookSignedRequestVerifierTests
{
    private const string AppSecret = "test-app-secret";

    private static string Sign(
        string userId, string secret = AppSecret, string algorithm = "HMAC-SHA256")
    {
        var payloadJson = JsonSerializer.Serialize(new
        {
            algorithm,
            issued_at = 1_700_000_000L,
            user_id = userId,
        });

        var payloadEncoded = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payloadEncoded));
        var signatureEncoded = Base64UrlEncode(signature);

        return $"{signatureEncoded}.{payloadEncoded}";
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');

    [Fact]
    public void A_correctly_signed_request_parses_and_carries_the_user_id()
    {
        var signedRequest = Sign("fb-user-123");

        var payload = FacebookSignedRequestVerifier.TryParse(signedRequest, AppSecret);

        Assert.NotNull(payload);
        Assert.Equal("fb-user-123", payload!.UserId);
    }

    [Fact]
    public void A_request_signed_with_the_wrong_secret_is_refused()
    {
        var signedRequest = Sign("fb-user-123", secret: "a-different-secret");

        var payload = FacebookSignedRequestVerifier.TryParse(signedRequest, AppSecret);

        Assert.Null(payload);
    }

    [Fact]
    public void A_request_naming_a_different_algorithm_is_refused()
    {
        // Even with a signature that verifies under the app secret — the format's own guarantee
        // is that a request either states HMAC-SHA256 or is not trusted, regardless of what
        // actually validates against the key.
        var signedRequest = Sign("fb-user-123", algorithm: "none");

        var payload = FacebookSignedRequestVerifier.TryParse(signedRequest, AppSecret);

        Assert.Null(payload);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-signed-request")]
    [InlineData("only-one-part-no-dot")]
    [InlineData("!!!invalid-base64!!!.!!!also-invalid!!!")]
    public void A_malformed_signed_request_is_refused(string? malformed)
    {
        var payload = FacebookSignedRequestVerifier.TryParse(malformed, AppSecret);

        Assert.Null(payload);
    }

    [Fact]
    public void A_tampered_payload_with_the_original_signature_is_refused()
    {
        var signedRequest = Sign("fb-user-123");
        var parts = signedRequest.Split('.');

        var tamperedPayload = Base64UrlEncode(
            Encoding.UTF8.GetBytes("""{"algorithm":"HMAC-SHA256","issued_at":1700000000,"user_id":"fb-user-999"}"""));

        var payload = FacebookSignedRequestVerifier.TryParse($"{parts[0]}.{tamperedPayload}", AppSecret);

        Assert.Null(payload);
    }
}
