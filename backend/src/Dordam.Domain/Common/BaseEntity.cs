namespace Dordam.Domain.Common;

/// <summary>
/// Base for every persisted entity. Ids are generated client-side as UUID v7 so rows stay
/// index-friendly in PostgreSQL while still being referenceable before they are saved.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public DateTimeOffset CreatedAtUtc { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; }
}
