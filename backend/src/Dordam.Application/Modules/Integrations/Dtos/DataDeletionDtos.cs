namespace Dordam.Application.Modules.Integrations.Dtos;

/// <summary>What the deletion-request endpoint hands back to Meta, before the controller adds the status URL.</summary>
public record DataDeletionAcceptedResult(string ConfirmationCode);

public record DataDeletionStatusResponse(
    string ConfirmationCode,
    bool Completed,
    DateTimeOffset RequestedAtUtc,
    DateTimeOffset? CompletedAtUtc);
