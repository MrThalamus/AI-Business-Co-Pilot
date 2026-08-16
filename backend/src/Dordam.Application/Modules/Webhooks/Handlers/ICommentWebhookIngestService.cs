using Dordam.Application.Modules.Webhooks.Dtos;

namespace Dordam.Application.Modules.Webhooks.Handlers;

/// <summary>
/// Turns a verified Meta "feed" change into a Comment row and a classification pass. Runs with
/// the tenant already resolved by the caller, same as IMessengerWebhookIngestService.
/// </summary>
public interface ICommentWebhookIngestService
{
    Task IngestAsync(MetaWebhookEntry entry, CancellationToken ct = default);
}
