namespace Dordam.Application.Common.Interfaces.Security;

/// <summary>
/// Hashes and verifies owner passwords. Kept behind an interface so the algorithm can be
/// upgraded without touching any use case.
/// </summary>
public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>False for a wrong password, a malformed hash, or an unknown format.</summary>
    bool Verify(string password, string hash);
}
