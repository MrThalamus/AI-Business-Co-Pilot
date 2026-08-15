using System.Security.Cryptography;
using System.Text;
using Dordam.Infrastructure.Security.WebhookVerification;

namespace Dordam.UnitTests.Webhooks;

/// <summary>
/// The signature check is the only thing standing between this webhook and a spoofed delivery —
/// these tests are about what it must refuse as much as what it accepts.
/// </summary>
public class MetaWebhookSignatureVerifierTests
{
    private const string AppSecret = "test-app-secret";

    private static string Sign(string body, string secret = AppSecret)
    {
        var hash = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body));

        return "sha256=" + Convert.ToHexString(hash).ToLowerInvariant();
    }

    [Fact]
    public void A_correctly_signed_body_is_accepted()
    {
        const string body = """{"object":"page","entry":[]}""";
        var signature = Sign(body);

        var result = MetaWebhookSignatureVerifier.Verify(
            Encoding.UTF8.GetBytes(body), signature, AppSecret);

        Assert.True(result);
    }

    [Fact]
    public void A_body_signed_with_the_wrong_secret_is_refused()
    {
        const string body = """{"object":"page","entry":[]}""";
        var signature = Sign(body, "a-different-secret");

        var result = MetaWebhookSignatureVerifier.Verify(
            Encoding.UTF8.GetBytes(body), signature, AppSecret);

        Assert.False(result);
    }

    [Fact]
    public void A_body_edited_after_signing_is_refused()
    {
        const string original = """{"object":"page","entry":[]}""";
        var signature = Sign(original);

        const string tampered = """{"object":"page","entry":[{"id":"999"}]}""";

        var result = MetaWebhookSignatureVerifier.Verify(
            Encoding.UTF8.GetBytes(tampered), signature, AppSecret);

        Assert.False(result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-signature")]
    [InlineData("sha1=deadbeef")] // right prefix shape, wrong algorithm
    public void A_missing_or_malformed_header_is_refused(string? header)
    {
        const string body = """{"object":"page","entry":[]}""";

        var result = MetaWebhookSignatureVerifier.Verify(
            Encoding.UTF8.GetBytes(body), header, AppSecret);

        Assert.False(result);
    }

    [Fact]
    public void A_signature_of_the_wrong_length_is_refused_without_throwing()
    {
        const string body = """{"object":"page","entry":[]}""";

        var result = MetaWebhookSignatureVerifier.Verify(
            Encoding.UTF8.GetBytes(body), "sha256=ab", AppSecret);

        Assert.False(result);
    }

    [Fact]
    public void An_empty_body_can_still_be_verified()
    {
        var signature = Sign(string.Empty);

        var result = MetaWebhookSignatureVerifier.Verify([], signature, AppSecret);

        Assert.True(result);
    }
}
