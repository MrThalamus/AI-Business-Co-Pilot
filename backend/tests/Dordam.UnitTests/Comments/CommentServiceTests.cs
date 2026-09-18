using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Comments.Dtos;
using Dordam.Application.Modules.Comments.Services;
using Dordam.Application.Modules.Inbox.Dtos;
using Dordam.Application.Modules.Inbox.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Marketing;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.Comments;

/// <summary>
/// CommentService, run against an in-memory SQLite DbContext so real tenant filters and status
/// transitions are exercised. The thing this pins down most: auto-reply only ever fires when all
/// three conditions hold at once — the post's own toggle, a routine intent, and sufficient
/// confidence — and a complaint never auto-posts no matter how confident the model is.
/// </summary>
public class CommentServiceTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();
    private static readonly Guid BusinessB = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;
    private readonly FakeClassifier _classifier = new();
    private readonly FakeReplier _replier = new();
    private readonly FakePrivateReplySender _privateReplySender = new();
    private readonly FakeInboxService _inbox = new();

    public CommentServiceTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(_options, new FixedTenant(BusinessA));
        _db.Database.EnsureCreated();

        _db.Businesses.AddRange(
            new Business
            {
                Id = BusinessA,
                Email = "a@shop.com.bd",
                PasswordHash = "x",
                OwnerName = "Owner A",
                BusinessName = "Shop A",
                FacebookPageId = "page-a",
                EncryptedPageAccessToken = "enc:page-token-a",
                PageTokenIsValid = true,
                PlanTier = PlanTier.Pro,
            },
            new Business
            {
                Id = BusinessB,
                Email = "b@shop.com.bd",
                PasswordHash = "x",
                OwnerName = "Owner B",
                BusinessName = "Shop B",
                PlanTier = PlanTier.Pro,
            });

        _db.SaveChanges();
    }

    private CommentService CreateService(Guid? tenantId)
    {
        var db = new DordamDbContext(_options, new FixedTenant(tenantId));

        return new CommentService(
            db, new FixedTenant(tenantId), _classifier, _replier, _privateReplySender, _inbox,
            new FakeTokenProtector());
    }

    private async Task<(Guid PostId, Guid CommentId, Guid ProductId)> SeedAsync(
        Guid businessId,
        bool autoReplyEnabled,
        StockStatus stockStatus = StockStatus.InStock,
        string commentText = "Is this available?",
        bool negotiationEnabled = false)
    {
        if (negotiationEnabled)
        {
            var business = await _db.Businesses.SingleAsync(b => b.Id == businessId);
            business.NegotiationEnabled = true;
        }

        var product = new Product
        {
            BusinessId = businessId,
            Name = "Jamdani Saree",
            Price = 3000m,
            PriceFloor = negotiationEnabled ? 2500m : null,
            NegotiationEnabled = negotiationEnabled,
            StockStatus = stockStatus,
            StockQuantity = stockStatus == StockStatus.InStock ? 5 : 0,
        };

        var post = new Post
        {
            BusinessId = businessId,
            Product = product,
            RawImageUrl = "/uploads/x/raw.png",
            Status = PostStatus.Published,
            Platform = SocialPlatform.Facebook,
            ExternalPostId = "ext-post-1",
            CommentAutoReplyEnabled = autoReplyEnabled,
        };

        var comment = new Comment
        {
            BusinessId = businessId,
            Post = post,
            Product = product,
            ExternalCommentId = $"comment-{Guid.NewGuid():N}",
            AuthorExternalId = "commenter-1",
            AuthorName = "Karim",
            Text = commentText,
            ReceivedAtUtc = DateTimeOffset.UtcNow,
            Status = CommentStatus.Received,
        };

        _db.Products.Add(product);
        _db.Posts.Add(post);
        _db.Comments.Add(comment);
        await _db.SaveChangesAsync();

        return (post.Id, comment.Id, product.Id);
    }

    // --- the auto-reply gate --------------------------------------------------------------

    [Fact]
    public async Task Auto_reply_fires_when_enabled_routine_and_confident()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: true);
        _classifier.Next = Result("availability", "Ji available ache!", 0.9, false, null);
        _replier.NextResult = new ReplyToCommentResult(true, "reply-1", null, false);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.True(result.IsSuccess);
        Assert.Equal(CommentStatus.AutoReplied, result.Value!.Status);
        Assert.True(result.Value.WasAutoReplied);
        Assert.Equal("Ji available ache!", result.Value.SentReply);
        Assert.Equal(1, _replier.CallCount);
    }

    [Fact]
    public async Task Auto_reply_does_not_fire_when_the_post_has_it_disabled()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: false);
        _classifier.Next = Result("availability", "Ji available ache!", 0.9, false, null);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.Equal(CommentStatus.FlaggedForOwner, result.Value!.Status);
        Assert.False(result.Value.WasAutoReplied);
        Assert.Equal(0, _replier.CallCount);
        Assert.Equal("Ji available ache!", result.Value.SuggestedReply);
    }

    [Fact]
    public async Task A_complaint_never_auto_posts_even_when_enabled_and_confident()
    {
        // The safety floor: complaint/ambiguous/other always flag, regardless of the per-post
        // toggle — this is not something the owner can turn off.
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: true);
        _classifier.Next = Result(
            "complaint", "Sorry to hear that.", 0.95, requiresEscalation: false, escalationReason: null);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.Equal(CommentStatus.FlaggedForOwner, result.Value!.Status);
        Assert.Equal(0, _replier.CallCount);
    }

    [Fact]
    public async Task Low_confidence_flags_even_when_the_intent_is_routine_and_enabled()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: true);
        _classifier.Next = Result("price", "Maybe ৳3000?", 0.3, false, null);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.Equal(CommentStatus.FlaggedForOwner, result.Value!.Status);
        Assert.Equal(0, _replier.CallCount);
    }

    [Fact]
    public async Task An_explicit_escalation_flag_flags_even_for_a_routine_intent()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: true);
        _classifier.Next = Result(
            "price", "reply", 0.95, requiresEscalation: true, escalationReason: "Discount ask.");

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.Equal(CommentStatus.FlaggedForOwner, result.Value!.Status);
    }

    [Fact]
    public async Task A_classification_failure_leaves_the_comment_as_received()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: true);
        _classifier.ThrowOnNextCall = true;

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Unavailable, result.Error);

        var stored = await _db.Comments.AsNoTracking().FirstAsync(c => c.Id == commentId);
        Assert.Equal(CommentStatus.Received, stored.Status);
    }

    [Fact]
    public async Task A_failed_auto_post_falls_back_to_flagged_rather_than_losing_the_classification()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: true);
        _classifier.Next = Result("availability", "Ji available ache!", 0.9, false, null);
        _replier.NextResult = new ReplyToCommentResult(false, null, "Rate limited", false);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.Equal(CommentStatus.FlaggedForOwner, result.Value!.Status);
        Assert.Equal("Ji available ache!", result.Value.SuggestedReply);
    }

    // --- price negotiation moves to a DM, never a public reply -----------------------------

    [Fact]
    public async Task A_price_comment_on_a_negotiable_product_routes_to_a_private_message_not_a_public_reply()
    {
        var (_, commentId, productId) = await SeedAsync(
            BusinessA, autoReplyEnabled: true, negotiationEnabled: true,
            commentText: "Can you do a discount on this?");
        _classifier.Next = Result("price", "Sure, ৳2500 last price for you!", 0.95, false, null);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.True(result.IsSuccess);

        // The private message opened the channel — this is the thing that actually reaches the
        // customer, and it must never carry the classifier's own (unbounded, unreviewed) reply.
        Assert.Equal(1, _privateReplySender.CallCount);
        Assert.DoesNotContain("2500", _privateReplySender.LastText);

        // The public thread gets only a content-free redirect — never the negotiation content.
        Assert.Equal(1, _replier.CallCount);
        Assert.DoesNotContain("2500", _replier.LastText);
        Assert.NotEqual("Sure, ৳2500 last price for you!", result.Value!.SentReply);

        // The real negotiation logic is reached through the same entry point a genuine DM uses —
        // not reimplemented here.
        Assert.Equal(1, _inbox.GenerateDraftCallCount);

        var conversation = await _db.Conversations.AsNoTracking()
            .SingleAsync(c => c.CustomerExternalId == "commenter-1");
        Assert.Equal(_inbox.LastConversationId, conversation.Id);
        Assert.Equal(productId, conversation.ProductId);
        Assert.Equal("Karim", conversation.CustomerName);

        var message = await _db.Messages.AsNoTracking()
            .SingleAsync(m => m.ConversationId == conversation.Id);
        Assert.Equal("Can you do a discount on this?", message.Text);
        Assert.Equal(MessageDirection.Inbound, message.Direction);

        Assert.Equal(CommentStatus.AutoReplied, result.Value.Status);
    }

    [Fact]
    public async Task A_price_comment_when_negotiation_is_not_enabled_is_unaffected_by_the_dm_routing()
    {
        // negotiationEnabled defaults false — the ordinary auto-reply path from before this change.
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: true);
        _classifier.Next = Result("price", "It's ৳3000.", 0.95, false, null);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.Equal(CommentStatus.AutoReplied, result.Value!.Status);
        Assert.Equal("It's ৳3000.", result.Value.SentReply);
        Assert.Equal(1, _replier.CallCount);
        Assert.Equal(0, _privateReplySender.CallCount);
        Assert.Equal(0, _inbox.GenerateDraftCallCount);
    }

    [Fact]
    public async Task A_non_price_intent_is_unaffected_even_when_negotiation_is_enabled()
    {
        var (_, commentId, _) = await SeedAsync(
            BusinessA, autoReplyEnabled: true, negotiationEnabled: true);
        _classifier.Next = Result("availability", "Ji available ache!", 0.9, false, null);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.Equal(CommentStatus.AutoReplied, result.Value!.Status);
        Assert.Equal("Ji available ache!", result.Value.SentReply);
        Assert.Equal(1, _replier.CallCount);
        Assert.Equal(0, _privateReplySender.CallCount);
        Assert.Equal(0, _inbox.GenerateDraftCallCount);
    }

    [Fact]
    public async Task DM_routing_fires_regardless_of_the_posts_own_auto_reply_toggle()
    {
        // Unconditional on purpose — see CommentService's class doc: this is a privacy safeguard,
        // not an auto-reply convenience.
        var (_, commentId, _) = await SeedAsync(
            BusinessA, autoReplyEnabled: false, negotiationEnabled: true);
        _classifier.Next = Result("price", "Best price ৳2600.", 0.95, false, null);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.Equal(1, _privateReplySender.CallCount);
        Assert.Equal(1, _inbox.GenerateDraftCallCount);
        Assert.NotEqual("Best price ৳2600.", result.Value!.SentReply);
        Assert.DoesNotContain("2600", _replier.LastText);
    }

    [Fact]
    public async Task A_failed_private_reply_flags_the_comment_and_never_opens_a_conversation()
    {
        var (_, commentId, _) = await SeedAsync(
            BusinessA, autoReplyEnabled: true, negotiationEnabled: true);
        _classifier.Next = Result("price", "Sure, ৳2500!", 0.95, false, null);
        _privateReplySender.NextResult = new PrivateReplyResult(false, "Rate limited", false);

        var result = await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.Equal(CommentStatus.FlaggedForOwner, result.Value!.Status);
        Assert.Equal(0, _replier.CallCount);
        Assert.Equal(0, _inbox.GenerateDraftCallCount);
        Assert.False(await _db.Conversations.AnyAsync(c => c.CustomerExternalId == "commenter-1"));
    }

    // --- restock tie-in ---------------------------------------------------------------------

    [Fact]
    public async Task An_availability_question_on_an_out_of_stock_product_joins_the_waitlist()
    {
        var (_, commentId, productId) = await SeedAsync(
            BusinessA, autoReplyEnabled: false, stockStatus: StockStatus.OutOfStock);
        _classifier.Next = Result("availability", "reply", 0.9, false, null);

        await CreateService(BusinessA).ClassifyAsync(commentId);

        var waiting = await _db.InquiryContacts.AsNoTracking()
            .Where(i => i.ProductId == productId)
            .ToListAsync();

        var entry = Assert.Single(waiting);
        Assert.Equal("commenter-1", entry.CustomerExternalId);
        Assert.True(entry.WantsRestockAlert);
    }

    [Fact]
    public async Task Asking_twice_does_not_duplicate_the_waitlist_entry()
    {
        var (_, commentId, productId) = await SeedAsync(
            BusinessA, autoReplyEnabled: false, stockStatus: StockStatus.OutOfStock);
        _classifier.Next = Result("availability", "reply", 0.9, false, null);
        await CreateService(BusinessA).ClassifyAsync(commentId);

        var (_, secondCommentId, _) = await SeedAsync(
            BusinessA, autoReplyEnabled: false, stockStatus: StockStatus.OutOfStock);
        // Force the same product by overwriting — simpler: re-seed same author on same product id
        var second = await _db.Comments.FirstAsync(c => c.Id == secondCommentId);
        second.ProductId = productId;
        second.AuthorExternalId = "commenter-1";
        await _db.SaveChangesAsync();

        await CreateService(BusinessA).ClassifyAsync(secondCommentId);

        var count = await _db.InquiryContacts.CountAsync(i => i.ProductId == productId);
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task An_in_stock_product_does_not_get_a_waitlist_entry()
    {
        var (_, commentId, productId) = await SeedAsync(
            BusinessA, autoReplyEnabled: false, stockStatus: StockStatus.InStock);
        _classifier.Next = Result("availability", "reply", 0.9, false, null);

        await CreateService(BusinessA).ClassifyAsync(commentId);

        Assert.False(await _db.InquiryContacts.AnyAsync(i => i.ProductId == productId));
    }

    // --- Meta permission usage (App Review evidence) ---------------------------------------

    [Fact]
    public async Task An_auto_reply_records_pages_manage_engagement_usage()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: true);
        _classifier.Next = Result("availability", "Ji available ache!", 0.9, false, null);

        await CreateService(BusinessA).ClassifyAsync(commentId);

        var usage = await _db.MetaPermissionUsages.AsNoTracking()
            .SingleAsync(u => u.BusinessId == BusinessA);
        Assert.Equal("pages_manage_engagement", usage.Permission);
    }

    [Fact]
    public async Task Routing_a_negotiation_comment_to_dm_records_pages_messaging_usage()
    {
        var (_, commentId, _) = await SeedAsync(
            BusinessA, autoReplyEnabled: true, negotiationEnabled: true);
        _classifier.Next = Result("price", "Sure, discount available!", 0.95, false, null);

        await CreateService(BusinessA).ClassifyAsync(commentId);

        var permissions = await _db.MetaPermissionUsages.AsNoTracking()
            .Where(u => u.BusinessId == BusinessA)
            .Select(u => u.Permission)
            .ToListAsync();

        Assert.Contains("pages_messaging", permissions);
    }

    // --- pilot interaction metrics ----------------------------------------------------------

    [Fact]
    public async Task Every_classification_records_a_pilot_metric_regardless_of_outcome()
    {
        // Flagged, not auto-replied — the metric still belongs here: a low-confidence classify is
        // exactly the kind of turn pilot reporting needs visibility into, not just the successes.
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: true);
        _classifier.Next = Result("complaint", "Sorry to hear that.", 0.73, false, null);

        await CreateService(BusinessA).ClassifyAsync(commentId);

        var metric = await _db.PilotInteractionMetrics.AsNoTracking()
            .SingleAsync(m => m.BusinessId == BusinessA);
        Assert.Equal("comment", metric.Channel);
        Assert.Equal(0.73, metric.ConfidenceScore);
        Assert.NotNull(metric.ResponseLatencyMs);
        Assert.True(metric.ResponseLatencyMs >= 0);
        Assert.Null(metric.NegotiationOutcome);
    }

    // --- owner actions ------------------------------------------------------------------------

    [Fact]
    public async Task Owner_reply_posts_and_marks_owner_replied()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: false);
        _replier.NextResult = new ReplyToCommentResult(true, "reply-2", null, false);

        var result = await CreateService(BusinessA)
            .ReplyAsync(commentId, new PostCommentReplyRequest { Text = "Ji available!" });

        Assert.True(result.IsSuccess);
        Assert.Equal(CommentStatus.OwnerReplied, result.Value!.Status);
        Assert.False(result.Value.WasAutoReplied);
        Assert.Equal("Ji available!", result.Value.SentReply);
    }

    [Fact]
    public async Task Replying_with_no_connected_page_returns_a_validation_error_not_unavailable()
    {
        // Distinct from a Graph-call failure: this is a precondition the owner can act on
        // (connect a Page), not a transient failure — it must map to 400, not 503.
        var (_, commentId, _) = await SeedAsync(BusinessB, autoReplyEnabled: false);

        var result = await CreateService(BusinessB)
            .ReplyAsync(commentId, new PostCommentReplyRequest { Text = "Hello" });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Validation, result.Error);
        Assert.Equal(0, _replier.CallCount);
    }

    [Fact]
    public async Task A_rejected_token_on_owner_reply_flips_page_token_is_valid()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: false);
        _replier.NextResult = new ReplyToCommentResult(false, null, "Token expired", true);

        var result = await CreateService(BusinessA)
            .ReplyAsync(commentId, new PostCommentReplyRequest { Text = "Ji available!" });

        Assert.False(result.IsSuccess);

        var business = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == BusinessA);
        Assert.False(business.PageTokenIsValid);
    }

    [Fact]
    public async Task Ignore_marks_the_comment_ignored_without_posting_anything()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: false);

        var result = await CreateService(BusinessA).IgnoreAsync(commentId);

        Assert.Equal(CommentStatus.Ignored, result.Value!.Status);
        Assert.Equal(0, _replier.CallCount);
    }

    // --- tenant isolation --------------------------------------------------------------------

    [Fact]
    public async Task A_business_cannot_read_or_act_on_another_businesss_comment()
    {
        var (_, commentId, _) = await SeedAsync(BusinessA, autoReplyEnabled: false);

        var getResult = await CreateService(BusinessB).GetAsync(commentId);
        Assert.Equal(ResultError.NotFound, getResult.Error);

        var replyResult = await CreateService(BusinessB)
            .ReplyAsync(commentId, new PostCommentReplyRequest { Text = "Hello" });
        Assert.Equal(ResultError.NotFound, replyResult.Error);

        var listResult = await CreateService(BusinessB).ListAsync(1, 20, null, null);
        Assert.Empty(listResult.Value!.Items);
    }

    // --- plan gating ---------------------------------------------------------------------

    [Fact]
    public async Task Classification_is_refused_once_a_free_tier_business_hits_its_monthly_cap()
    {
        var freeBusinessId = Guid.CreateVersion7();

        _db.Businesses.Add(new Business
        {
            Id = freeBusinessId, Email = "free@shop.com.bd", PasswordHash = "x",
            OwnerName = "Free Owner", BusinessName = "Free Shop", PlanTier = PlanTier.Free,
        });

        for (var i = 0; i < UsageLimits.FreeCommentClassificationsPerMonth; i++)
        {
            _db.AiUsageEvents.Add(new AiUsageEvent
            {
                BusinessId = freeBusinessId,
                Feature = UsageLimits.CommentClassify,
                OccurredAtUtc = DateTimeOffset.UtcNow,
            });
        }

        await _db.SaveChangesAsync();

        var (_, commentId, _) = await SeedAsync(freeBusinessId, autoReplyEnabled: false);

        var result = await CreateService(freeBusinessId).ClassifyAsync(commentId);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.PlanRequired, result.Error);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    private static CommentClassificationResult Result(
        string intent, string reply, double confidence, bool requiresEscalation, string? escalationReason) =>
        new()
        {
            Intent = intent,
            Reply = reply,
            Confidence = confidence,
            RequiresEscalation = requiresEscalation,
            EscalationReason = escalationReason,
        };

    private sealed class FixedTenant(Guid? businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }

    private sealed class FakeTokenProtector : ITokenProtector
    {
        public string Protect(string plaintext) => $"enc:{plaintext}";

        public string? Unprotect(string ciphertext) =>
            ciphertext.StartsWith("enc:", StringComparison.Ordinal) ? ciphertext[4..] : null;
    }

    private sealed class FakeClassifier : ICommentClassifier
    {
        public CommentClassificationResult Next { get; set; } =
            new() { Intent = "other", Reply = "default", Confidence = 0.9 };

        public bool ThrowOnNextCall { get; set; }

        public Task<CommentClassificationResult> ClassifyAsync(
            CommentClassificationRequest request, CancellationToken ct = default)
        {
            if (ThrowOnNextCall)
            {
                ThrowOnNextCall = false;

                throw new InvalidOperationException("Simulated provider failure.");
            }

            return Task.FromResult(Next);
        }
    }

    private sealed class FakeReplier : ICommentReplier
    {
        public ReplyToCommentResult NextResult { get; set; } = new(true, "reply-default", null, false);

        public int CallCount { get; private set; }
        public string? LastText { get; private set; }

        public Task<ReplyToCommentResult> ReplyAsync(
            ReplyToCommentRequest request, CancellationToken ct = default)
        {
            CallCount++;
            LastText = request.Text;

            return Task.FromResult(NextResult);
        }
    }

    private sealed class FakePrivateReplySender : ICommentPrivateReplySender
    {
        public PrivateReplyResult NextResult { get; set; } = new(true, null, false);

        public int CallCount { get; private set; }
        public string? LastText { get; private set; }

        public Task<PrivateReplyResult> SendAsync(PrivateReplyRequest request, CancellationToken ct = default)
        {
            CallCount++;
            LastText = request.Text;

            return Task.FromResult(NextResult);
        }
    }

    /// <summary>
    /// Only GenerateDraftAsync is exercised by CommentService — the real negotiation math it would
    /// trigger is InboxServiceTests/NegotiationServiceTests' job, not this file's. This fake just
    /// confirms CommentService reaches it, with the right conversation, and nothing more.
    /// </summary>
    private sealed class FakeInboxService : IInboxService
    {
        public int GenerateDraftCallCount { get; private set; }
        public Guid? LastConversationId { get; private set; }

        public Task<Result<ConversationResponse>> GenerateDraftAsync(
            Guid id, string? language = null, CancellationToken ct = default)
        {
            GenerateDraftCallCount++;
            LastConversationId = id;

            return Task.FromResult(Result<ConversationResponse>.Success(new ConversationResponse()));
        }

        public Task<Result<PagedResult<ConversationResponse>>> ListAsync(
            int page, int pageSize, ConversationStatus? status, bool? requiresAttention,
            CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Result<ConversationDetailResponse>> GetAsync(Guid id, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Result<ConversationResponse>> SendReplyAsync(
            Guid id, SendReplyRequest request, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Result<ConversationResponse>> CloseAsync(Guid id, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Result<ConversationResponse>> RefreshCustomerNameAsync(
            Guid id, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Result<ConversationResponse>> SetCustomerNameAsync(
            Guid id, string? name, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<Result<PagedResult<AutoSentMessageLogResponse>>> ListAutoSentLogAsync(
            int page, int pageSize, CancellationToken ct = default) =>
            throw new NotImplementedException();
    }
}
