namespace Dordam.Application.Common.Interfaces.Security;

/// <summary>
/// Encrypts Page access tokens at rest. Ciphertext is what sits in the database; the plaintext
/// exists only in memory, immediately before a Graph API call, and is never logged or returned
/// to the frontend.
/// </summary>
public interface ITokenProtector
{
    string Protect(string plaintext);

    /// <summary>Null when the value cannot be decrypted — a rotated key, or a corrupted row.</summary>
    string? Unprotect(string ciphertext);
}
