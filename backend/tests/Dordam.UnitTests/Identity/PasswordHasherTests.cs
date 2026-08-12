using System.Text;
using Dordam.Infrastructure.Identity.Passwords;

namespace Dordam.UnitTests.Identity;

public class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void Verify_accepts_the_password_it_hashed()
    {
        const string password = "ChotoDokan#2026";

        Assert.True(_hasher.Verify(password, _hasher.Hash(password)));
    }

    [Fact]
    public void Verify_rejects_the_wrong_password()
    {
        var hash = _hasher.Hash("ChotoDokan#2026");

        Assert.False(_hasher.Verify("ChotoDokan#2027", hash));
    }

    [Fact]
    public void Hash_never_returns_the_plaintext()
    {
        const string password = "ChotoDokan#2026";

        var hash = _hasher.Hash(password);

        Assert.NotEqual(password, hash);
        Assert.DoesNotContain(password, hash);
        Assert.StartsWith("$2", hash);
    }

    [Fact]
    public void Hashing_the_same_password_twice_gives_different_hashes()
    {
        const string password = "ChotoDokan#2026";

        var first = _hasher.Hash(password);
        var second = _hasher.Hash(password);

        // Different salts, so two sellers who pick the same password do not look alike in the
        // table and one cracked hash does not reveal the other.
        Assert.NotEqual(first, second);
        Assert.True(_hasher.Verify(password, first));
        Assert.True(_hasher.Verify(password, second));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("AQAAAAIAAYagAAAAEF/nYxdeadbeef")] // a leftover ASP.NET Identity hash
    public void Verify_returns_false_for_a_hash_it_cannot_read(string storedHash)
    {
        Assert.False(_hasher.Verify("ChotoDokan#2026", storedHash));
    }

    [Fact]
    public void Passwords_longer_than_the_bcrypt_72_byte_limit_are_not_truncated()
    {
        // Plain bcrypt only reads the first 72 bytes. These two differ only after byte 72, so
        // under plain bcrypt the second would verify against the first's hash. Enhanced mode
        // SHA-384 pre-hashes, so the whole password counts.
        var password = new string('a', 72) + "TAIL-ONE";
        var differsAfter72 = new string('a', 72) + "TAIL-TWO";

        var hash = _hasher.Hash(password);

        Assert.True(_hasher.Verify(password, hash));
        Assert.False(_hasher.Verify(differsAfter72, hash));
    }

    [Fact]
    public void A_long_bangla_password_survives_a_round_trip()
    {
        // Bangla is ~3 bytes per character in UTF-8, so this passphrase is well past the 72-byte
        // limit that plain bcrypt would silently cut off.
        const string password = "আমারদোকানেরগোপননম্বরএকদুইতিনচার";

        Assert.True(Encoding.UTF8.GetByteCount(password) > 72);
        Assert.True(_hasher.Verify(password, _hasher.Hash(password)));
    }
}
