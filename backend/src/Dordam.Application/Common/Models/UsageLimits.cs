namespace Dordam.Application.Common.Models;

/// <summary>
/// Free tier's monthly caps on the two AI calls that cost real money regardless of plan —
/// Marketing's image/caption generation and Inbox's reply drafting. Pro has no cap on either.
/// The month is calendar-UTC, same boundary Analytics already uses for "today" — recomputed on
/// every check rather than tracked by a resettable counter, so there is nothing to reset.
/// </summary>
public static class UsageLimits
{
    public const string MarketingGenerate = "marketing_generate";

    public const string InboxDraft = "inbox_draft";

    public const string CommentClassify = "comment_classify";

    public const int FreeMarketingGeneratesPerMonth = 10;

    public const int FreeInboxDraftsPerMonth = 50;

    public const int FreeCommentClassificationsPerMonth = 50;

    public static DateTimeOffset StartOfCurrentMonthUtc()
    {
        var now = DateTimeOffset.UtcNow;

        return new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
    }
}
