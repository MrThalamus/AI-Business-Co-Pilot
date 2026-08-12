using BCrypt.Net;
using IAppPasswordHasher = Dordam.Application.Common.Interfaces.Security.IPasswordHasher;
using BCryptNet = BCrypt.Net.BCrypt;

namespace Dordam.Infrastructure.Identity.Passwords;

/// <summary>
/// BCrypt password hashing. The salt is generated per password and stored inside the hash
/// string, so no separate salt column is needed.
/// </summary>
public class PasswordHasher : IAppPasswordHasher
{
    /// <summary>
    /// Cost exponent: each step doubles the work. 12 lands around 250-400 ms per hash, which is
    /// slow enough to blunt offline cracking and fast enough for a login request.
    /// </summary>
    private const int WorkFactor = 12;

    // Enhanced mode SHA-384 pre-hashes the password before bcrypt. Plain bcrypt silently
    // truncates its input at 72 *bytes*, and a Bangla password runs about 3 bytes per character
    // in UTF-8 — roughly 24 characters before it starts being cut off. Hashing and verifying
    // must both stay on enhanced mode; mixing the two makes every login fail.
    public string Hash(string password) =>
        BCryptNet.EnhancedHashPassword(password, WorkFactor);

    public bool Verify(string password, string hash)
    {
        if (string.IsNullOrEmpty(hash))
        {
            return false;
        }

        try
        {
            return BCryptNet.EnhancedVerify(password, hash);
        }
        catch (SaltParseException)
        {
            // Not a bcrypt hash at all — a malformed value, or one left over from a previous
            // hashing scheme. That is a failed login, not a server error.
            return false;
        }
    }
}
