using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dordam.Api.Security;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Modules.Integrations.Services;
using Dordam.Application.Modules.Webhooks.Dtos;
using Dordam.Application.Modules.Webhooks.Handlers;
using Dordam.Infrastructure.Configuration;
using Dordam.Infrastructure.Security.WebhookVerification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dordam.Api.Webhooks;

/// <summary>
/// Where Facebook delivers Messenger events AND Page-feed events (comments), and where it sends a
/// data deletion request when someone removes this app. Everything here is anonymous by
/// necessity — Meta calls this directly, with no bearer token — which is why every action verifies
/// its own request before doing anything else, and why the tenant for an event is resolved by a
/// Page-id lookup rather than read from a claim. See <c>HttpContextTenantProvider</c> for why that
/// lookup is safe.
/// </summary>
[Route("api/webhooks/meta")]
[AllowAnonymous]
public class MetaWebhookController(
    IOptions<MetaOptions> metaOptions,
    IDordamDbContext db,
    IMessengerWebhookIngestService messengerIngest,
    ICommentWebhookIngestService commentIngest,
    IDataDeletionService dataDeletion,
    ILogger<MetaWebhookController> logger) : ControllerBase
{
    private readonly MetaOptions _options = metaOptions.Value;

    /// <summary>Meta's one-time subscription handshake.</summary>
    [HttpGet]
    public IActionResult Verify(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? verifyToken,
        [FromQuery(Name = "hub.challenge")] string? challenge)
    {
        // An empty configured token must never match — it means the webhook simply isn't set up
        // yet, not that any token is acceptable.
        if (mode != "subscribe"
            || string.IsNullOrEmpty(_options.WebhookVerifyToken)
            || !FixedTimeEqualsString(verifyToken, _options.WebhookVerifyToken))
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        return Content(challenge ?? string.Empty, "text/plain");
    }

    /// <summary>
    /// Event delivery. Always 200 once the signature is valid — including for a Page this
    /// deployment does not know about — so this endpoint can never be used to enumerate which
    /// Page ids are connected, and so Meta does not retry-storm something that will never resolve
    /// differently.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting("meta-webhook")]
    public async Task<IActionResult> Receive(CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, ct);
        var rawBody = buffer.ToArray();

        var signature = Request.Headers["X-Hub-Signature-256"].FirstOrDefault();

        if (!MetaWebhookSignatureVerifier.Verify(rawBody, signature, _options.AppSecret))
        {
            logger.LogWarning("Rejected a Meta webhook delivery with an invalid or missing signature.");

            return StatusCode(StatusCodes.Status403Forbidden);
        }

        MetaWebhookEnvelope? envelope;

        try
        {
            envelope = JsonSerializer.Deserialize<MetaWebhookEnvelope>(rawBody);
        }
        catch (JsonException)
        {
            // Signed but unparsable — acknowledge anyway. There is nothing a retry would fix.
            logger.LogWarning("A signed Meta webhook delivery could not be parsed.");

            return Ok();
        }

        foreach (var entry in envelope?.Entry ?? [])
        {
            if (string.IsNullOrWhiteSpace(entry.PageId))
            {
                continue;
            }

            // Business is deliberately unfiltered, so this lookup works with no tenant resolved
            // yet — it is what resolves one.
            var business = await db.Businesses.AsNoTracking()
                .FirstOrDefaultAsync(b => b.FacebookPageId == entry.PageId, ct);

            if (business is null)
            {
                // Page ID only — never message content, which could carry customer data.
                logger.LogWarning(
                    "Received a Meta webhook event for an unrecognized page {PageId}.", entry.PageId);

                continue;
            }

            HttpContext.SetResolvedTenant(business.Id);

            logger.LogInformation(
                "Matched a Meta webhook event for Page {PageId} to Business {BusinessId} "
                    + "({MessagingCount} messaging, {ChangesCount} changes).",
                entry.PageId, business.Id, entry.Messaging.Count, entry.Changes.Count);

            // Each ingest service reads only its own sub-list (messaging[] vs. changes[]) and
            // no-ops on an entry that carries the other — no dispatcher needed to tell them apart.
            await messengerIngest.IngestAsync(entry, ct);
            await commentIngest.IngestAsync(entry, ct);
        }

        return Ok();
    }

    /// <summary>
    /// Meta's data deletion callback — <c>https://developers.facebook.com/docs/development/create-an-app/app-dashboard/data-deletion-callback</c>.
    /// Verified here rather than in a service, same reasoning as <see cref="Receive"/>: this is the
    /// one layer allowed to reach the Infrastructure-layer signed-request verifier, so
    /// <see cref="IDataDeletionService"/> never has to be trusted with the raw signed string.
    /// </summary>
    [HttpPost("deletion")]
    public async Task<IActionResult> RequestDeletion(
        [FromForm(Name = "signed_request")] string? signedRequest, CancellationToken ct)
    {
        var payload = FacebookSignedRequestVerifier.TryParse(signedRequest, _options.AppSecret);

        if (payload?.UserId is not { } facebookUserId)
        {
            logger.LogWarning("Rejected a data deletion request with an invalid or missing signed_request.");

            return StatusCode(StatusCodes.Status403Forbidden);
        }

        var result = await dataDeletion.RequestDeletionAsync(facebookUserId, ct);

        // Absolute, per Meta's spec for this response — a relative path is not a valid "url".
        var statusUrl = $"{Request.Scheme}://{Request.Host}/api/webhooks/meta/deletion/{result.ConfirmationCode}";

        return Ok(new { url = statusUrl, confirmation_code = result.ConfirmationCode });
    }

    /// <summary>The page the <see cref="RequestDeletion"/> response's <c>url</c> points to.</summary>
    [HttpGet("deletion/{code}")]
    public async Task<IActionResult> GetDeletionStatus(string code, CancellationToken ct)
    {
        var status = await dataDeletion.GetStatusAsync(code, ct);

        return status is null ? NotFound() : Ok(status);
    }

    private static bool FixedTimeEqualsString(string? actual, string expected)
    {
        if (actual is null)
        {
            return false;
        }

        var actualBytes = Encoding.UTF8.GetBytes(actual);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);

        return actualBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }
}
