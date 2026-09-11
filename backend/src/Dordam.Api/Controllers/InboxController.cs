using Dordam.Application.Modules.Inbox.Dtos;
using Dordam.Application.Modules.Inbox.Services;
using Dordam.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// The unified inbox. Always suggest-only: <c>reply</c> is the one endpoint that reaches a real
/// customer, and it is always an explicit owner call — see <c>InboxService</c>.
/// </summary>
[Route("api/inbox")]
[Authorize]
public class InboxController(IInboxService inbox) : ApiControllerBase
{
    [HttpGet("conversations")]
    [ProducesResponseType<Application.Common.Models.PagedResult<ConversationResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] ConversationStatus? status = null,
        [FromQuery] bool? requiresAttention = null)
    {
        var result = await inbox.ListAsync(page, pageSize, status, requiresAttention, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpGet("conversations/{id:guid}")]
    [ProducesResponseType<ConversationDetailResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var result = await inbox.GetAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Generates or regenerates the AI draft. Does not send anything.</summary>
    [HttpPost("conversations/{id:guid}/draft")]
    [ProducesResponseType<ConversationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GenerateDraft(Guid id, GenerateDraftRequest request, CancellationToken ct)
    {
        var result = await inbox.GenerateDraftAsync(id, request.Language, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// The only endpoint that reaches a real customer. Takes the exact text to send — see
    /// <see cref="SendReplyRequest"/> for why that is not implicit.
    /// </summary>
    [HttpPost("conversations/{id:guid}/reply")]
    [ProducesResponseType<ConversationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reply(Guid id, SendReplyRequest request, CancellationToken ct)
    {
        var result = await inbox.SendReplyAsync(id, request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpPost("conversations/{id:guid}/close")]
    [ProducesResponseType<ConversationResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct)
    {
        var result = await inbox.CloseAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>Permanent — see <see cref="IInboxService.DeleteAsync"/> for what does and does not go with it.</summary>
    [HttpDelete("conversations/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await inbox.DeleteAsync(id, ct);

        return result.IsSuccess ? NoContent() : Problem(result);
    }

    /// <summary>
    /// Re-attempts the Messenger profile lookup right now instead of waiting for the customer's
    /// next message. Always 200, even when the name is still null afterward — see
    /// <see cref="IInboxService.RefreshCustomerNameAsync"/>.
    /// </summary>
    [HttpPost("conversations/{id:guid}/refresh-customer-name")]
    [ProducesResponseType<ConversationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RefreshCustomerName(Guid id, CancellationToken ct)
    {
        var result = await inbox.RefreshCustomerNameAsync(id, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>
    /// The owner naming the customer by hand — see <see cref="IInboxService.SetCustomerNameAsync"/>
    /// for why this, not the Graph lookup, is the reliable path in practice.
    /// </summary>
    [HttpPatch("conversations/{id:guid}/customer-name")]
    [ProducesResponseType<ConversationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetCustomerName(
        Guid id, SetCustomerNameRequest request, CancellationToken ct)
    {
        var result = await inbox.SetCustomerNameAsync(id, request.Name, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    /// <summary>The DM auto-send audit trail — every reply sent without the owner reviewing it first.</summary>
    [HttpGet("auto-sent-log")]
    [ProducesResponseType<Application.Common.Models.PagedResult<AutoSentMessageLogResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAutoSentLog(
        CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var result = await inbox.ListAutoSentLogAsync(page, pageSize, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
