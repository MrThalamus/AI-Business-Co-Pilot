using System.Text.Json;

namespace Dordam.Infrastructure.Integrations.Meta.Graph;

/// <summary>
/// Reads a Graph API error body. Lives in one place because the "code 190 means the token was
/// rejected" rule now has three call sites, and a rule about credentials being revoked is not one
/// you want three slightly different copies of.
/// </summary>
public static class GraphError
{
    /// <summary>
    /// Graph reports an expired or revoked token as error code 190 (subcodes distinguish the
    /// reason). That case is separated out so the owner is prompted to reconnect rather than
    /// shown a generic failure.
    /// </summary>
    private const int TokenRejectedCode = 190;

    public static (string Message, bool TokenRejected) Read(string body, string fallbackMessage)
    {
        try
        {
            using var document = JsonDocument.Parse(body);

            if (!document.RootElement.TryGetProperty("error", out var error))
            {
                return (fallbackMessage, false);
            }

            var message = error.TryGetProperty("message", out var m)
                ? m.GetString() ?? fallbackMessage
                : fallbackMessage;

            var code = error.TryGetProperty("code", out var c) && c.TryGetInt32(out var value)
                ? value
                : 0;

            return (message, code == TokenRejectedCode);
        }
        catch (JsonException)
        {
            return (fallbackMessage, false);
        }
    }
}
