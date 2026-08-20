using System.Security.Cryptography;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Security.TokenProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Integrations;

/// <summary>
/// These are about portability, not secrecy. The bug this protector replaced was a Page token
/// encrypted by one machine's Data Protection key ring and undecryptable by any other — so the
/// property worth pinning down is that ciphertext travels between independent instances that share
/// only a configured key, and that a wrong key degrades to null rather than throwing.
/// </summary>
public class ConfiguredKeyTokenProtectorTests
{
    private const string PageToken = "EAAG-a-page-access-token-value";

    private static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private static ConfiguredKeyTokenProtector Create(string key) =>
        new(
            Options.Create(new SecurityOptions { TokenEncryptionKey = key }),
            NullLogger<ConfiguredKeyTokenProtector>.Instance);

    [Fact]
    public void A_protected_token_round_trips()
    {
        var protector = Create(NewKey());

        Assert.Equal(PageToken, protector.Unprotect(protector.Protect(PageToken)));
    }

    [Fact]
    public void A_token_protected_by_one_instance_is_readable_by_another_with_the_same_key()
    {
        // The whole point of the change: "the deployed instance encrypted it" and "this machine
        // is decrypting it" are different processes with no shared filesystem, only a shared key.
        var key = NewKey();
        var ciphertext = Create(key).Protect(PageToken);

        Assert.Equal(PageToken, Create(key).Unprotect(ciphertext));
    }

    [Fact]
    public void The_same_plaintext_does_not_produce_the_same_ciphertext_twice()
    {
        // A fresh nonce per call, so identical tokens are not linkable in a database dump.
        var protector = Create(NewKey());

        Assert.NotEqual(protector.Protect(PageToken), protector.Protect(PageToken));
    }

    [Fact]
    public void A_token_from_a_different_key_comes_back_null()
    {
        var ciphertext = Create(NewKey()).Protect(PageToken);

        // Null rather than an exception: callers treat it as "reconnect the Page", and an
        // unhandled throw here would take down whatever request happened to touch the token.
        Assert.Null(Create(NewKey()).Unprotect(ciphertext));
    }

    [Fact]
    public void A_tampered_token_comes_back_null()
    {
        var key = NewKey();
        var raw = Convert.FromBase64String(Create(key).Protect(PageToken));

        // Flip a bit in the ciphertext body; AES-GCM's tag must reject it.
        raw[^1] ^= 0xFF;

        Assert.Null(Create(key).Unprotect(Convert.ToBase64String(raw)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-base64!")]
    public void An_unusable_key_fails_at_construction_rather_than_at_first_use(string key)
    {
        // Loud at startup beats silent at the first Graph call — see the class doc.
        Assert.Throws<InvalidOperationException>(() => Create(key));
    }

    [Fact]
    public void A_key_that_is_too_short_is_rejected()
    {
        Assert.Throws<InvalidOperationException>(
            () => Create(Convert.ToBase64String(RandomNumberGenerator.GetBytes(16))));
    }

    [Fact]
    public void A_value_in_the_old_data_protection_format_comes_back_null()
    {
        // Existing rows written before this change are not in this format. They must read as
        // undecryptable so the owner is prompted to reconnect, not crash the request.
        var legacyLooking = Convert.ToBase64String("CfDJ8Legacy-Data-Protection-Payload"u8.ToArray());

        Assert.Null(Create(NewKey()).Unprotect(legacyLooking));
    }
}
