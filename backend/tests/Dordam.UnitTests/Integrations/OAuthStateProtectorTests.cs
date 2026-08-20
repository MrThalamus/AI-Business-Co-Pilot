using Dordam.Application.Common.Interfaces.Security;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Security.TokenProtection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Dordam.UnitTests.Integrations;

/// <summary>
/// The OAuth state is the only thing tying an anonymous callback to a business, so these tests are
/// about what it must refuse rather than what it accepts. Anything that is not a currently-valid
/// state has to come back null — and it has to do so without the caller being able to tell which
/// kind of invalid it was.
/// </summary>
public class OAuthStateProtectorTests
{
    private static DataProtectionOAuthStateProtector CreateProtector() =>
        new(
            DataProtectionProvider.Create(nameof(OAuthStateProtectorTests)),
            NullLogger<DataProtectionOAuthStateProtector>.Instance);

    [Fact]
    public void A_protected_state_round_trips_to_the_same_business_and_nonce()
    {
        var protector = CreateProtector();
        var businessId = Guid.CreateVersion7();
        var nonce = Guid.NewGuid();

        var state = protector.Protect(businessId, nonce, TimeSpan.FromMinutes(10));

        var recovered = protector.TryUnprotect(state);

        Assert.NotNull(recovered);
        Assert.Equal(businessId, recovered.BusinessId);
        Assert.Equal(nonce, recovered.Nonce);
    }

    [Fact]
    public void The_business_id_is_not_readable_from_the_state()
    {
        // The state travels through Facebook's servers and the seller's browser history. The
        // tenant id has no business being legible there.
        var protector = CreateProtector();
        var businessId = Guid.CreateVersion7();

        var state = protector.Protect(businessId, Guid.NewGuid(), TimeSpan.FromMinutes(10));

        Assert.DoesNotContain(businessId.ToString("N"), state, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(businessId.ToString("D"), state, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_tampered_state_is_refused()
    {
        var protector = CreateProtector();

        var state = protector.Protect(Guid.CreateVersion7(), Guid.NewGuid(), TimeSpan.FromMinutes(10));

        // Flip one character. Data Protection authenticates the payload, so this must not survive.
        var tampered = state[..^2] + (state[^2] == 'A' ? 'B' : 'A') + state[^1];

        Assert.Null(protector.TryUnprotect(tampered));
    }

    [Fact]
    public void A_truncated_state_is_refused()
    {
        var protector = CreateProtector();

        var state = protector.Protect(Guid.CreateVersion7(), Guid.NewGuid(), TimeSpan.FromMinutes(10));

        Assert.Null(protector.TryUnprotect(state[..(state.Length / 2)]));
    }

    [Fact]
    public void An_expired_state_is_refused()
    {
        var protector = CreateProtector();

        // The expiry lives inside the ciphertext, so this needs no clock injection and no waiting.
        var state = protector.Protect(
            Guid.CreateVersion7(), Guid.NewGuid(), TimeSpan.FromMilliseconds(-1));

        Assert.Null(protector.TryUnprotect(state));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-state")]
    [InlineData("../../etc/passwd")]
    public void Garbage_is_refused_rather_than_throwing(string? garbage)
    {
        var protector = CreateProtector();

        Assert.Null(protector.TryUnprotect(garbage));
    }

    [Fact]
    public void A_value_protected_for_the_page_token_purpose_is_not_a_valid_state()
    {
        // This is the point of using a separate purpose string. A stored Page access token must
        // not be presentable as a state, nor a state redeemable as a token — the wrong one fails
        // to unprotect instead of being quietly accepted.
        var provider = DataProtectionProvider.Create(nameof(OAuthStateProtectorTests));

        // Page tokens are keyed from configuration rather than the Data Protection key ring, so
        // the two schemes no longer even share a format — but the property under test is the same
        // one, and it is worth keeping asserted rather than assumed.
        var pageTokenProtector = new ConfiguredKeyTokenProtector(
            Options.Create(new SecurityOptions
            {
                TokenEncryptionKey = Convert.ToBase64String(new byte[32]),
            }),
            NullLogger<ConfiguredKeyTokenProtector>.Instance);

        var stateProtector = new DataProtectionOAuthStateProtector(
            provider, NullLogger<DataProtectionOAuthStateProtector>.Instance);

        var pageTokenCiphertext = pageTokenProtector.Protect("EAAG-a-page-access-token");

        Assert.Null(stateProtector.TryUnprotect(pageTokenCiphertext));
    }

    [Fact]
    public void A_state_from_another_application_is_not_accepted()
    {
        // Different key ring, same purpose. Stands in for a state minted by a different deployment.
        var ours = CreateProtector();

        var theirs = new DataProtectionOAuthStateProtector(
            DataProtectionProvider.Create("SomeOtherApplication"),
            NullLogger<DataProtectionOAuthStateProtector>.Instance);

        var foreignState = theirs.Protect(
            Guid.CreateVersion7(), Guid.NewGuid(), TimeSpan.FromMinutes(10));

        Assert.Null(ours.TryUnprotect(foreignState));
    }

    [Fact]
    public void Two_states_for_the_same_input_are_different_ciphertexts()
    {
        var protector = CreateProtector();
        var businessId = Guid.CreateVersion7();
        var nonce = Guid.NewGuid();

        var first = protector.Protect(businessId, nonce, TimeSpan.FromMinutes(10));
        var second = protector.Protect(businessId, nonce, TimeSpan.FromMinutes(10));

        Assert.NotEqual(first, second);
    }
}
