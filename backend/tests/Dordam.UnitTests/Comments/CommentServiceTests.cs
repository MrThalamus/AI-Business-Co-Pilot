using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Comments.Dtos;
using Dordam.Application.Modules.Comments.Services;
using Dordam.Domain.Enums;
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
            },
            new Business
            {
                Id = BusinessB,
                Email = "b@shop.com.bd",
                PasswordHash = "x",
                OwnerName = "Owner B",
                BusinessName = "Shop B",
            });

        _db.SaveChanges();
    }

    private CommentService CreateService(Guid? tenantId)
    {
        var db = new DordamDbContext(_options, new FixedTenant(tenantId));

        return new CommentService(db, new FixedTenant(tenantId), _classifier, _replier, new FakeTokenProtector());
    }

    private async Task<(Guid PostId, Guid CommentId, Guid ProductId)> SeedAsync(
        Guid businessId,
        bool autoReplyEnabled,
        StockStatus stockStatus = StockStatus.InStock,
        string commentText = "Is this available?")
    {
        var product = new Product
        {
            BusinessId = businessId,
            Name = "Jamdani Saree",
            Price = 3000m,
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

        public Task<ReplyToCommentResult> ReplyAsync(
            ReplyToCommentRequest request, CancellationToken ct = default)
        {
            CallCount++;

            return Task.FromResult(NextResult);
        }
    }
}
