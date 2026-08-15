using System.Text.Json.Serialization;

namespace Dordam.Application.Modules.Webhooks.Dtos;

/// <summary>
/// The shape of a Messenger webhook delivery, as Meta sends it. Only the fields the ingest
/// service actually reads are modelled — everything else in the real payload is ignored by
/// System.Text.Json rather than mapped, which is deliberate: this is the one place in the system
/// that parses attacker-reachable JSON (a forged signature is required to reach it at all, but the
/// shape itself should still stay as narrow as what is used).
/// </summary>
public class MetaWebhookEnvelope
{
    [JsonPropertyName("object")]
    public string? Object { get; set; }

    [JsonPropertyName("entry")]
    public List<MetaWebhookEntry> Entry { get; set; } = [];
}

public class MetaWebhookEntry
{
    /// <summary>The Facebook Page this event was delivered for.</summary>
    [JsonPropertyName("id")]
    public string? PageId { get; set; }

    [JsonPropertyName("messaging")]
    public List<MetaMessagingEvent> Messaging { get; set; } = [];
}

public class MetaMessagingEvent
{
    [JsonPropertyName("sender")]
    public MetaThreadParticipant? Sender { get; set; }

    [JsonPropertyName("recipient")]
    public MetaThreadParticipant? Recipient { get; set; }

    [JsonPropertyName("timestamp")]
    public long? Timestamp { get; set; }

    [JsonPropertyName("message")]
    public MetaMessageContent? Message { get; set; }
}

public class MetaThreadParticipant
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }
}

public class MetaMessageContent
{
    /// <summary>Graph's message id — the key that makes redelivery upserts idempotent.</summary>
    [JsonPropertyName("mid")]
    public string? Mid { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    /// <summary>
    /// True for a message the Page itself sent (an owner reply made directly in Messenger/Business
    /// Suite rather than through the co-pilot). Ignored by the ingest service — echoes are not
    /// inbound customer messages and must not be treated as one.
    /// </summary>
    [JsonPropertyName("is_echo")]
    public bool? IsEcho { get; set; }
}
