using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Imaging;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Interfaces.Storage;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Marketing.Dtos;
using Dordam.Application.Modules.Marketing.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Marketing;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.Marketing;

/// <summary>
/// The human-in-the-loop guarantee, pinned down: a post can only reach a seller's real audience
/// by way of an explicit owner approval. These run against an in-memory SQLite database so the
/// real DbContext, tenant filters and status transitions are exercised rather than mocked.
/// </summary>
public class PostApprovalTests : IDisposable
{
    private static readonly Guid BusinessId = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DordamDbContext _db;
    private readonly RecordingPublisher _publisher = new();
    private readonly PostService _service;

    public PostApprovalTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DordamDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new DordamDbContext(options, new FixedTenant(BusinessId));
        _db.Database.EnsureCreated();

        _db.Businesses.Add(new Business
        {
            Id = BusinessId,
            Email = "seller@shop.com.bd",
            PasswordHash = "x",
            OwnerName = "Owner",
            BusinessName = "Test Shop",
            FacebookPageId = "page-1",
            EncryptedPageAccessToken = "cipher",
            PageTokenIsValid = true,
        });
        _db.SaveChanges();

        _service = new PostService(
            _db,
            new FixedTenant(BusinessId),
            new FakeStorage(),
            new FakeRefiner(),
            new FakeCaptionGenerator(),
            _publisher,
            new FakeTokenProtector());
    }

    private async Task<Guid> SeedPostAsync(PostStatus status, string? finalCaption = null)
    {
        var post = new Post
        {
            BusinessId = BusinessId,
            RawImageUrl = "/uploads/raw.jpg",
            Status = status,
            FinalCaption = finalCaption,
            GeneratedCaption = "generated caption",
            Platform = SocialPlatform.Facebook,
        };

        _db.Posts.Add(post);
        await _db.SaveChangesAsync();

        return post.Id;
    }

    [Theory]
    [InlineData(PostStatus.Draft)]
    [InlineData(PostStatus.AwaitingApproval)]
    [InlineData(PostStatus.Rejected)]
    [InlineData(PostStatus.PublishFailed)]
    public async Task Publishing_is_refused_for_anything_the_owner_has_not_approved(PostStatus status)
    {
        var id = await SeedPostAsync(status, finalCaption: "ready to go");

        var result = await _service.PublishAsync(id);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Conflict, result.Error);

        // The decisive assertion: nothing reached the Page.
        Assert.Empty(_publisher.Published);
    }

    [Fact]
    public async Task An_approved_post_publishes_the_exact_caption_the_owner_approved()
    {
        var id = await SeedPostAsync(PostStatus.AwaitingApproval);

        await _service.ApproveAsync(id, new ApprovePostRequest { EditedCaption = "Owner's own words ৳1,250" });
        var result = await _service.PublishAsync(id);

        Assert.True(result.IsSuccess);
        Assert.Equal(PostStatus.Published, result.Value!.Status);

        var sent = Assert.Single(_publisher.Published);
        Assert.Equal("Owner's own words ৳1,250", sent);
    }

    [Fact]
    public async Task Approving_without_an_edit_keeps_the_generated_caption()
    {
        var id = await SeedPostAsync(PostStatus.AwaitingApproval);

        var result = await _service.ApproveAsync(id, new ApprovePostRequest());

        Assert.True(result.IsSuccess);
        Assert.Equal("generated caption", result.Value!.FinalCaption);
        Assert.NotNull(result.Value.ApprovedAtUtc);
    }

    [Fact]
    public async Task A_draft_cannot_be_approved_without_a_caption()
    {
        var post = new Post
        {
            BusinessId = BusinessId,
            RawImageUrl = "/uploads/raw.jpg",
            Status = PostStatus.AwaitingApproval,
            Platform = SocialPlatform.Facebook,
        };
        _db.Posts.Add(post);
        await _db.SaveChangesAsync();

        var result = await _service.ApproveAsync(post.Id, new ApprovePostRequest());

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Validation, result.Error);
    }

    [Fact]
    public async Task Regenerating_an_approved_post_is_refused()
    {
        var id = await SeedPostAsync(PostStatus.AwaitingApproval);
        await _service.ApproveAsync(id, new ApprovePostRequest());

        // Otherwise a fresh caption could replace approved text and publish without a second
        // decision — the approval would no longer mean anything.
        var result = await _service.GenerateAsync(id, new GenerateCaptionRequest());

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Conflict, result.Error);
    }

    [Fact]
    public async Task Rejecting_clears_the_approval_so_it_cannot_publish()
    {
        var id = await SeedPostAsync(PostStatus.AwaitingApproval);
        await _service.ApproveAsync(id, new ApprovePostRequest());

        await _service.RejectAsync(id, new RejectPostRequest { Reason = "Wrong price" });
        var publish = await _service.PublishAsync(id);

        Assert.False(publish.IsSuccess);
        Assert.Empty(_publisher.Published);
    }

    [Fact]
    public async Task A_revoked_page_token_marks_the_connection_invalid_instead_of_failing_silently()
    {
        _publisher.NextResultIsTokenRejection = true;

        var id = await SeedPostAsync(PostStatus.AwaitingApproval);
        await _service.ApproveAsync(id, new ApprovePostRequest());

        var result = await _service.PublishAsync(id);

        Assert.True(result.IsSuccess);
        Assert.Equal(PostStatus.PublishFailed, result.Value!.Status);

        // The owner gets prompted to reconnect rather than wondering why nothing posts.
        var business = await _db.Businesses.FirstAsync(b => b.Id == BusinessId);
        Assert.False(business.PageTokenIsValid);
    }

    // Note: the happy path of GenerateAsync is not covered here. It orders owner style samples
    // by DateTimeOffset, which the SQLite provider cannot translate to ORDER BY — a limitation of
    // this in-memory harness, not of the code (PostgreSQL translates it fine). That path is
    // verified against a real PostgreSQL database instead. The refusal case below does not reach
    // the query, so it runs here.

    [Fact]
    public async Task Generate_is_refused_once_a_free_tier_business_hits_its_monthly_cap()
    {
        // This business defaults to PlanTier.Free (never set above). The cap check runs and
        // short-circuits before the DateTimeOffset-ordering query the note above describes, so
        // this refusal case is reachable here even though the happy path is not.
        for (var i = 0; i < UsageLimits.FreeMarketingGeneratesPerMonth; i++)
        {
            _db.AiUsageEvents.Add(new AiUsageEvent
            {
                BusinessId = BusinessId,
                Feature = UsageLimits.MarketingGenerate,
                OccurredAtUtc = DateTimeOffset.UtcNow,
            });
        }

        await _db.SaveChangesAsync();

        var id = await SeedPostAsync(PostStatus.Draft);

        var result = await _service.GenerateAsync(id, new GenerateCaptionRequest());

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.PlanRequired, result.Error);
    }

    [Fact]
    public async Task A_published_post_cannot_be_deleted_through_the_api()
    {
        var id = await SeedPostAsync(PostStatus.AwaitingApproval);
        await _service.ApproveAsync(id, new ApprovePostRequest());
        await _service.PublishAsync(id);

        var result = await _service.DeleteAsync(id);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Conflict, result.Error);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    // --- test doubles ---

    private sealed class FixedTenant(Guid businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }

    private sealed class FakeStorage : IFileStorage
    {
        public Task<string> SaveAsync(
            Guid businessId, Stream content, string fileName, string contentType, CancellationToken ct = default) =>
            Task.FromResult($"/uploads/{businessId}/{fileName}");

        public Task<Stream?> OpenAsync(string url, CancellationToken ct = default) =>
            Task.FromResult<Stream?>(new MemoryStream([1, 2, 3]));

        public Task DeleteAsync(string url, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeRefiner : IImageRefiner
    {
        public Task<ImageRefinementResult> RefineAsync(
            Guid businessId, string rawImageUrl, CancellationToken ct = default) =>
            Task.FromResult(new ImageRefinementResult(null, false, "none"));
    }

    private sealed class FakeCaptionGenerator : ICaptionGenerator
    {
        public Task<CaptionResult> GenerateAsync(CaptionRequest request, CancellationToken ct = default) =>
            Task.FromResult(new CaptionResult
            {
                Caption = "generated caption",
                Hashtags = ["dhaka"],
                Language = "banglish",
            });
    }

    private sealed class FakeTokenProtector : ITokenProtector
    {
        public string Protect(string plaintext) => plaintext;

        public string? Unprotect(string ciphertext) => ciphertext;
    }

    private sealed class RecordingPublisher : IPagePublisher
    {
        public List<string> Published { get; } = [];

        public bool NextResultIsTokenRejection { get; set; }

        public Task<PublishResult> PublishPhotoPostAsync(
            PublishRequest request, CancellationToken ct = default)
        {
            if (NextResultIsTokenRejection)
            {
                return Task.FromResult(
                    new PublishResult(false, null, "Session has expired.", true));
            }

            Published.Add(request.Caption);

            return Task.FromResult(new PublishResult(true, "page-1_9999", null, false));
        }
    }
}
