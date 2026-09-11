using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Comments.Dtos;
using Dordam.Application.Modules.Comments.Services;
using Dordam.Application.Modules.Webhooks.Dtos;
using Dordam.Application.Modules.Webhooks.Handlers;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Marketing;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dordam.UnitTests.Comments;

/// <summary>
/// CommentWebhookIngestService against an in-memory SQLite DbContext. Mirrors
/// MessengerWebhookIngestServiceTests' shape: idempotent redelivery, the echo guard, and the
/// "no tracked post, no context to classify against" refusal.
/// </summary>
public class CommentWebhookIngestServiceTests : IDisposable
{
    private static readonly Guid BusinessId = Guid.CreateVersion7();
    private const string PageId = "page-a";

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DordamDbContext _db;
    private readonly FakeCommentService _comments = new();
    private readonly CommentWebhookIngestService _service;
    private Guid _postId;

    public CommentWebhookIngestServiceTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DordamDbContext>().UseSqlite(_connection).Options;

        _db = new DordamDbContext(options, new FixedTenant(BusinessId));
        _db.Database.EnsureCreated();

        _db.Businesses.Add(new Business
        {
            Id = BusinessId,
            Email = "a@shop.com.bd",
            PasswordHash = "x",
            OwnerName = "Owner",
            BusinessName = "Shop",
            FacebookPageId = PageId,
        });

        var post = new Post
        {
            BusinessId = BusinessId,
            RawImageUrl = "/uploads/x/raw.png",
            Status = PostStatus.Published,
            Platform = SocialPlatform.Facebook,
            ExternalPostId = "tracked-post-1",
        };

        _db.Posts.Add(post);
        _db.SaveChanges();
        _postId = post.Id;

        _service = new CommentWebhookIngestService(
            _db, new FixedTenant(BusinessId), _comments, NullLogger<CommentWebhookIngestService>.Instance);
    }

    private static MetaWebhookEntry Entry(MetaChangeValue value) => new()
    {
        PageId = PageId,
        Changes = [new MetaChangeEvent { Field = "feed", Value = value }],
    };

    [Fact]
    public async Task A_new_comment_on_a_tracked_post_is_stored_and_classified()
    {
        await _service.IngestAsync(Entry(new MetaChangeValue
        {
            Item = "comment",
            Verb = "add",
            CommentId = "c-1",
            PostId = "tracked-post-1",
            SenderId = "customer-1",
            SenderName = "Karim",
            Message = "Is this available?",
            CreatedTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }));

        var stored = await _db.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.ExternalCommentId == "c-1");

        Assert.NotNull(stored);
        Assert.Equal(_postId, stored!.PostId);
        Assert.Equal("Is this available?", stored.Text);
        Assert.Equal(1, _comments.ClassifyCallCount);

        // The real name Meta sent inline with the comment — no separate profile lookup needed or
        // made, unlike Messenger's PSID-only payload.
        Assert.Equal("Karim", stored.AuthorName);
    }

    [Fact]
    public async Task A_comment_with_no_sender_name_in_the_payload_stores_null_not_a_placeholder()
    {
        // Rare (Meta normally includes it), but the field is nullable — confirm the ingest path
        // never invents a name to fill the gap.
        await _service.IngestAsync(Entry(new MetaChangeValue
        {
            Item = "comment",
            Verb = "add",
            CommentId = "c-no-name",
            PostId = "tracked-post-1",
            SenderId = "customer-2",
            SenderName = null,
            Message = "Price koto?",
            CreatedTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        }));

        var stored = await _db.Comments.AsNoTracking()
            .SingleAsync(c => c.ExternalCommentId == "c-no-name");

        Assert.Null(stored.AuthorName);
    }

    [Fact]
    public async Task A_redelivered_comment_is_not_stored_twice()
    {
        var value = new MetaChangeValue
        {
            Item = "comment", Verb = "add", CommentId = "c-2", PostId = "tracked-post-1",
            SenderId = "customer-1", Message = "Hello",
        };

        await _service.IngestAsync(Entry(value));
        await _service.IngestAsync(Entry(value));

        var count = await _db.Comments.CountAsync(c => c.ExternalCommentId == "c-2");
        Assert.Equal(1, count);
        Assert.Equal(1, _comments.ClassifyCallCount);
    }

    [Fact]
    public async Task A_comment_from_the_page_itself_is_skipped_as_an_echo()
    {
        await _service.IngestAsync(Entry(new MetaChangeValue
        {
            Item = "comment", Verb = "add", CommentId = "c-3", PostId = "tracked-post-1",
            SenderId = PageId, Message = "Thanks for asking!",
        }));

        Assert.False(await _db.Comments.AnyAsync(c => c.ExternalCommentId == "c-3"));
        Assert.Equal(0, _comments.ClassifyCallCount);
    }

    [Fact]
    public async Task A_comment_on_an_untracked_post_is_skipped()
    {
        await _service.IngestAsync(Entry(new MetaChangeValue
        {
            Item = "comment", Verb = "add", CommentId = "c-4", PostId = "some-organic-post",
            SenderId = "customer-1", Message = "Nice!",
        }));

        Assert.False(await _db.Comments.AnyAsync(c => c.ExternalCommentId == "c-4"));
        Assert.Equal(0, _comments.ClassifyCallCount);
    }

    [Fact]
    public async Task An_edit_or_removal_verb_is_ignored()
    {
        await _service.IngestAsync(Entry(new MetaChangeValue
        {
            Item = "comment", Verb = "edited", CommentId = "c-5", PostId = "tracked-post-1",
            SenderId = "customer-1", Message = "Edited text",
        }));

        Assert.False(await _db.Comments.AnyAsync(c => c.ExternalCommentId == "c-5"));
    }

    [Fact]
    public async Task A_non_feed_field_is_ignored()
    {
        await _service.IngestAsync(new MetaWebhookEntry
        {
            PageId = PageId,
            Changes =
            [
                new MetaChangeEvent
                {
                    Field = "ratings",
                    Value = new MetaChangeValue { Item = "rating", Verb = "add" },
                },
            ],
        });

        Assert.Equal(0, _comments.ClassifyCallCount);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    private sealed class FixedTenant(Guid? businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }

    private sealed class FakeCommentService : ICommentService
    {
        public int ClassifyCallCount { get; private set; }

        public Task<Result<PagedResult<CommentResponse>>> ListAsync(
            int page, int pageSize, CommentStatus? status, Guid? postId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<Result<CommentResponse>> GetAsync(Guid id, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<Result<CommentResponse>> ClassifyAsync(Guid id, string? language = null, CancellationToken ct = default)
        {
            ClassifyCallCount++;

            return Task.FromResult(Result<CommentResponse>.Success(new CommentResponse { Id = id }));
        }

        public Task<Result<CommentResponse>> ReplyAsync(
            Guid id, PostCommentReplyRequest request, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<Result<CommentResponse>> IgnoreAsync(Guid id, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
