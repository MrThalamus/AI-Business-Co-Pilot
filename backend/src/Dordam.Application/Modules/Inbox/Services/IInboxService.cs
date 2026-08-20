using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Inbox.Dtos;
using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Inbox.Services;

/// <summary>
/// The unified inbox. Every conversation crosses this service on the way to the owner — including
/// the webhook ingest path, which runs it with the tenant already resolved by the caller rather
/// than a JWT (see HttpContextTenantProvider.SetResolvedTenant) — so there is exactly one place
/// draft generation and the human-in-the-loop send gate are implemented, not two.
/// </summary>
public interface IInboxService
{
    Task<Result<PagedResult<ConversationResponse>>> ListAsync(
        int page,
        int pageSize,
        ConversationStatus? status,
        bool? requiresAttention,
        CancellationToken ct = default);

    Task<Result<ConversationDetailResponse>> GetAsync(Guid id, CancellationToken ct = default);

    /// <summary>Generates or regenerates the cached AI draft for a conversation.</summary>
    /// <param name="language">
    /// bangla, banglish, or english. Null uses the business's default language — pass a value to
    /// override just this one regenerate.
    /// </param>
    Task<Result<ConversationResponse>> GenerateDraftAsync(
        Guid id, string? language = null, CancellationToken ct = default);

    /// <summary>
    /// The only path that reaches a real customer. Always an explicit owner action — see
    /// <see cref="SendReplyRequest"/> for why it takes the exact text rather than "send the cache".
    /// </summary>
    Task<Result<ConversationResponse>> SendReplyAsync(
        Guid id,
        SendReplyRequest request,
        CancellationToken ct = default);

    Task<Result<ConversationResponse>> CloseAsync(Guid id, CancellationToken ct = default);

    /// <summary>The auto-send audit trail — every DM sent without the owner reviewing it first.</summary>
    Task<Result<PagedResult<AutoSentMessageLogResponse>>> ListAutoSentLogAsync(
        int page, int pageSize, CancellationToken ct = default);
}
