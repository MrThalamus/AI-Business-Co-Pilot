using Dordam.Application.Modules.Webhooks.Dtos;

namespace Dordam.Application.Modules.Webhooks.Handlers;

/// <summary>
/// Turns a verified Messenger webhook delivery into Conversation/Message rows and a fresh AI
/// draft. Runs with the tenant already resolved by the caller — see
/// HttpContextTenantProvider.SetResolvedTenant — so it uses IDordamDbContext/ITenantProvider like
/// any other service, with no explicit businessId parameter of its own.
/// </summary>
public interface IMessengerWebhookIngestService
{
    Task IngestAsync(MetaWebhookEntry entry, CancellationToken ct = default);
}
