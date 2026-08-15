using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Dordam.Infrastructure.Integrations.Meta.Graph;

/// <summary>
/// Computes <c>appsecret_proof</c>: an HMAC-SHA256 of the access token, keyed with the app secret.
///
/// It proves to Meta that a call carrying a token also comes from the app that owns it, so a token
/// stolen on its own is useless. Meta only enforces this when "Require app secret" is switched on
/// in the app dashboard — sending it unconditionally means flipping that switch is a setting
/// change rather than an outage.
///
/// The proof is derived from the app secret, so treat it as secret-adjacent: never log it.
/// </summary>
public static class GraphAppSecretProof
{
    public static string For(string accessToken, string appSecret)
    {
        var hash = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(appSecret),
            Encoding.UTF8.GetBytes(accessToken));

        return Convert.ToHexString(hash).ToLower(CultureInfo.InvariantCulture);
    }
}
