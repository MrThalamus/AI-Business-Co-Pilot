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

    /// <summary>Page-feed events — comments land here, structurally unrelated to messaging.</summary>
    [JsonPropertyName("changes")]
    public List<MetaChangeEvent> Changes { get; set; } = [];
}

public class MetaChangeEvent
{
    /// <summary>"feed" for post/comment activity. Other fields (e.g. ratings) are not modelled.</summary>
    [JsonPropertyName("field")]
    public string? Field { get; set; }

    [JsonPropertyName("value")]
    public MetaChangeValue? Value { get; set; }
}

public class MetaChangeValue
{
    /// <summary>"comment", "post", "reaction"... only "comment" is read.</summary>
    [JsonPropertyName("item")]
    public string? Item { get; set; }

    /// <summary>"add", "edited", "remove"... only "add" is read; edits and removals are skipped.</summary>
    [JsonPropertyName("verb")]
    public string? Verb { get; set; }

    [JsonPropertyName("comment_id")]
    public string? CommentId { get; set; }

    /// <summary>The post this comment is on — how the ingest service finds the linked Product.</summary>
    [JsonPropertyName("post_id")]
    public string? PostId { get; set; }

    [JsonPropertyName("sender_id")]
    public string? SenderId { get; set; }

    [JsonPropertyName("sender_name")]
    public string? SenderName { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    /// <summary>Unix seconds, not milliseconds — a different unit from Messenger's "timestamp".</summary>
    [JsonPropertyName("created_time")]
    public long? CreatedTime { get; set; }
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
