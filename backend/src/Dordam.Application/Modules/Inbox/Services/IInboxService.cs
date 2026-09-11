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

    /// <summary>
    /// Removes the conversation and its messages permanently — distinct from
    /// <see cref="CloseAsync"/>, which just hides it from the working queue. Any negotiation tied
    /// to this thread survives (its <c>ConversationId</c> is set null by the database, never
    /// cascaded) — that history is what Growth Analytics and pilot metrics are built on, and
    /// deleting a conversation is not a request to erase it.
    /// </summary>
    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Re-attempts the Graph name lookup for this conversation's customer right now, rather than
    /// waiting for their next inbound message to trigger the same self-healing check ingest
    /// already does on every new message (see MessengerWebhookIngestService). Still just
    /// best-effort — a stale Page token or a still-missing pages_messaging scope leaves
    /// CustomerName null, the same ordinary outcome as before, not a failure.
    /// </summary>
    Task<Result<ConversationResponse>> RefreshCustomerNameAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Sets the customer's display name by hand. The only reliable way to name a thread in
    /// practice — Meta's Graph API rejects the profile-name lookup for most PSIDs with a generic
    /// "missing permissions" error even when pages_messaging is granted, a platform restriction
    /// <see cref="RefreshCustomerNameAsync"/> cannot work around.
    /// </summary>
    Task<Result<ConversationResponse>> SetCustomerNameAsync(
        Guid id, string? name, CancellationToken ct = default);

    /// <summary>The auto-send audit trail — every DM sent without the owner reviewing it first.</summary>
    Task<Result<PagedResult<AutoSentMessageLogResponse>>> ListAutoSentLogAsync(
        int page, int pageSize, CancellationToken ct = default);
}
