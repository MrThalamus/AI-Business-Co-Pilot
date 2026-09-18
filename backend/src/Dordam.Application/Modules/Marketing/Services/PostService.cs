using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Imaging;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Interfaces.Storage;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Marketing.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Analytics;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Integrations;
using Dordam.Domain.Modules.Marketing;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Marketing.Services;

/// <summary>
/// The content pipeline: raw photo in, published post out, with the owner's decision in the
/// middle. The status transitions here are the human-in-the-loop guarantee — a post can only
/// reach <see cref="PostStatus.Published"/> by way of <see cref="PostStatus.Approved"/>, and
/// only <see cref="ApproveAsync"/> can set that.
/// </summary>
public class PostService(
    IDordamDbContext db,
    ITenantProvider tenant,
    IFileStorage storage,
    IImageRefiner imageRefiner,
    ICaptionGenerator captionGenerator,
    IPagePublisher publisher,
    ITokenProtector tokenProtector) : IPostService
{
    private const int MaxPageSize = 100;

    /// <summary>How many of the owner's writing samples are sent with a caption request.</summary>
    private const int StyleSampleCount = 5;

    public async Task<Result<PagedResult<PostResponse>>> ListAsync(
        int page,
        int pageSize,
        PostStatus? status,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PagedResult<PostResponse>>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > MaxPageSize ? 20 : pageSize;

        var query = db.Posts.AsNoTracking().Include(p => p.Product).AsQueryable();

        if (status is { } wanted)
        {
            query = query.Where(p => p.Status == wanted);
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(p => p.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Result<PagedResult<PostResponse>>.Success(new PagedResult<PostResponse>
        {
            Items = [.. items.Select(ToResponse)],
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
        });
    }

    public async Task<Result<PostResponse>> GetAsync(Guid id, CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PostResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var post = await db.Posts.AsNoTracking()
            .Include(p => p.Product)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        return post is null
            ? Result<PostResponse>.Failure(ResultError.NotFound, "Post not found.")
            : Result<PostResponse>.Success(ToResponse(post));
    }

    public async Task<Result<PostImage>> OpenImageAsync(
        Guid id,
        string variant,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PostImage>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        // The lookup goes through the tenant filter, so another seller's post id is simply not
        // found — the URL on disk is never taken from the caller.
        var post = await db.Posts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);

        if (post is null)
        {
            return Result<PostImage>.Failure(ResultError.NotFound, "Post not found.");
        }

        var url = variant.Equals("raw", StringComparison.OrdinalIgnoreCase)
            ? post.RawImageUrl
            : post.RefinedImageUrl ?? post.RawImageUrl;

        var content = await storage.OpenAsync(url, ct);

        return content is null
            ? Result<PostImage>.Failure(ResultError.NotFound, "The image is missing from storage.")
            : Result<PostImage>.Success(new PostImage(content, ContentTypeFor(url)));
    }

    public async Task<Result<PostResponse>> CreateDraftAsync(
        Guid? productId,
        Stream photo,
        string fileName,
        string contentType,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<PostResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        // The product is looked up through the tenant-filtered set, so a product id belonging to
        // another seller simply is not found. Loaded rather than just checked, so the response
        // can name it.
        Product? product = null;

        if (productId is { } wantedProduct)
        {
            product = await db.Products.FirstOrDefaultAsync(p => p.Id == wantedProduct, ct);

            if (product is null)
            {
                return Result<PostResponse>.Failure(ResultError.NotFound, "Product not found.");
            }
        }

        var rawImageUrl = await storage.SaveAsync(businessId, photo, fileName, contentType, ct);

        var post = new Post
        {
            BusinessId = businessId,
            ProductId = productId,
            Product = product,
            RawImageUrl = rawImageUrl,
            Status = PostStatus.Draft,
            Platform = SocialPlatform.Facebook,
        };

        db.Posts.Add(post);
        await db.SaveChangesAsync(ct);

        return Result<PostResponse>.Success(ToResponse(post));
    }

    public async Task<Result<PostResponse>> GenerateAsync(
        Guid id,
        GenerateCaptionRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<PostResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var post = await db.Posts.Include(p => p.Product).FirstOrDefaultAsync(p => p.Id == id, ct);

        if (post is null)
        {
            return Result<PostResponse>.Failure(ResultError.NotFound, "Post not found.");
        }

        // Regenerating an approved or published post would let new text reach a Page without a
        // second decision, so it is refused outright.
        if (post.Status is PostStatus.Approved or PostStatus.Published)
        {
            return Result<PostResponse>.Failure(
                ResultError.Conflict,
                "This post has already been approved. Reject it first if you want a new caption.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<PostResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        if (business.PlanTier != PlanTier.Pro)
        {
            var monthStart = UsageLimits.StartOfCurrentMonthUtc();

            // >= on DateTimeOffset filtered client-side, same reasoning as every other
            // DateTimeOffset comparison in this codebase — SQLite (used in tests) cannot
            // translate it; PostgreSQL (production) translates the query fine either way.
            var occurredAtUtc = await db.AiUsageEvents
                .Where(e => e.BusinessId == businessId && e.Feature == UsageLimits.MarketingGenerate)
                .Select(e => e.OccurredAtUtc)
                .ToListAsync(ct);

            var usedThisMonth = occurredAtUtc.Count(d => d >= monthStart);

            if (usedThisMonth >= UsageLimits.FreeMarketingGeneratesPerMonth)
            {
                return Result<PostResponse>.Failure(
                    ResultError.PlanRequired,
                    $"You've used all {UsageLimits.FreeMarketingGeneratesPerMonth} free AI generations "
                        + "this month. Upgrade to Pro for unlimited Marketing generation.");
            }
        }

        db.AiUsageEvents.Add(new AiUsageEvent
        {
            BusinessId = businessId,
            Feature = UsageLimits.MarketingGenerate,
            OccurredAtUtc = DateTimeOffset.UtcNow,
        });

        var refinement = await imageRefiner.RefineAsync(businessId, post.RawImageUrl, ct);

        post.RefinedImageUrl = refinement.RefinedImageUrl;
        post.ImageWasRefined = refinement.WasRefined;
        post.ImageRefinementProvider = refinement.ProviderName;

        var styleSamples = await db.OwnerStyleSamples
            .AsNoTracking()
            .OrderByDescending(s => s.CapturedAtUtc)
            .Take(StyleSampleCount)
            .Select(s => s.SampleText)
            .ToListAsync(ct);

        CaptionResult caption;

        try
        {
            caption = await captionGenerator.GenerateAsync(
                new CaptionRequest(
                    BusinessName: business.BusinessName,
                    ProductName: post.Product?.Name ?? "this product",
                    ProductDescription: post.Product?.Description,
                    Price: post.Product?.Price ?? 0m,
                    InStock: post.Product is null || post.Product.StockStatus == StockStatus.InStock,
                    OwnerStyleSamples: styleSamples,
                    PreferredLanguage: request.Language ?? business.PreferredLanguage),
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A caption provider that is down, misconfigured or rate-limited is an expected
            // operational state, not a crash. The draft is left intact so the owner can retry
            // without re-uploading the photo.
            post.FailureReason = "The caption could not be generated. Try again in a moment.";
            await db.SaveChangesAsync(ct);

            return Result<PostResponse>.Failure(
                ResultError.Unavailable,
                "The caption service is not available right now. The draft has been kept — try again.");
        }

        post.GeneratedCaption = Compose(caption.Caption, caption.Hashtags);
        post.Status = PostStatus.AwaitingApproval;
        post.FailureReason = null;

        await db.SaveChangesAsync(ct);

        return Result<PostResponse>.Success(ToResponse(post));
    }

    public async Task<Result<PostResponse>> ApproveAsync(
        Guid id,
        ApprovePostRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PostResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var post = await db.Posts.Include(p => p.Product).FirstOrDefaultAsync(p => p.Id == id, ct);

        if (post is null)
        {
            return Result<PostResponse>.Failure(ResultError.NotFound, "Post not found.");
        }

        if (post.Status is not PostStatus.AwaitingApproval)
        {
            return Result<PostResponse>.Failure(
                ResultError.Conflict,
                $"Only a post awaiting approval can be approved; this one is {post.Status}.");
        }

        var finalCaption = string.IsNullOrWhiteSpace(request.EditedCaption)
            ? post.GeneratedCaption
            : request.EditedCaption.Trim();

        if (string.IsNullOrWhiteSpace(finalCaption))
        {
            return Result<PostResponse>.Failure(
                ResultError.Validation,
                "There is no caption to approve. Generate one first, or supply an edited caption.");
        }

        // Whatever is stored here is exactly what publishes — the generated text is kept alongside
        // it, so an edit is visible as an edit rather than overwriting the record.
        post.FinalCaption = finalCaption;
        post.Status = PostStatus.Approved;
        post.ApprovedAtUtc = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);

        return Result<PostResponse>.Success(ToResponse(post));
    }

    public async Task<Result<PostResponse>> RejectAsync(
        Guid id,
        RejectPostRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PostResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var post = await db.Posts.Include(p => p.Product).FirstOrDefaultAsync(p => p.Id == id, ct);

        if (post is null)
        {
            return Result<PostResponse>.Failure(ResultError.NotFound, "Post not found.");
        }

        if (post.Status is PostStatus.Published)
        {
            return Result<PostResponse>.Failure(
                ResultError.Conflict, "A published post cannot be rejected.");
        }

        post.Status = PostStatus.Rejected;
        post.FinalCaption = null;
        post.ApprovedAtUtc = null;
        post.FailureReason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        await db.SaveChangesAsync(ct);

        return Result<PostResponse>.Success(ToResponse(post));
    }

    public async Task<Result<PostResponse>> PublishAsync(Guid id, CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<PostResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var post = await db.Posts.Include(p => p.Product).FirstOrDefaultAsync(p => p.Id == id, ct);

        if (post is null)
        {
            return Result<PostResponse>.Failure(ResultError.NotFound, "Post not found.");
        }

        // The gate. Everything else in this method is mechanics; this line is the promise that
        // nothing reaches a seller's audience without them having said yes.
        if (post.Status is not PostStatus.Approved)
        {
            return Result<PostResponse>.Failure(
                ResultError.Conflict,
                $"Only an approved post can be published; this one is {post.Status}.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business?.FacebookPageId is null || business.EncryptedPageAccessToken is null)
        {
            return Result<PostResponse>.Failure(
                ResultError.Validation,
                "No Facebook Page is connected. Connect a Page before publishing.");
        }

        if (!business.PageTokenIsValid)
        {
            return Result<PostResponse>.Failure(
                ResultError.Validation,
                "The Facebook Page connection has expired. Reconnect the Page and try again.");
        }

        var pageToken = tokenProtector.Unprotect(business.EncryptedPageAccessToken);

        if (pageToken is null)
        {
            business.PageTokenIsValid = false;
            await db.SaveChangesAsync(ct);

            return Result<PostResponse>.Failure(
                ResultError.Validation,
                "The stored Page token could not be read. Reconnect the Page and try again.");
        }

        var imageUrl = post.RefinedImageUrl ?? post.RawImageUrl;
        await using var image = await storage.OpenAsync(imageUrl, ct);

        if (image is null)
        {
            return Result<PostResponse>.Failure(
                ResultError.Validation, "The post image is missing from storage.");
        }

        var result = await publisher.PublishPhotoPostAsync(
            new PublishRequest(
                PageId: business.FacebookPageId,
                PageAccessToken: pageToken,
                Caption: post.FinalCaption!,
                ImageStream: image,
                FileName: Path.GetFileName(imageUrl)),
            ct);

        if (!result.Success)
        {
            post.Status = PostStatus.PublishFailed;
            post.FailureReason = result.FailureReason;

            // A revoked token is the documented silent-failure mode: flag it so the owner is
            // prompted to reconnect rather than wondering why nothing posts any more.
            if (result.TokenRejected)
            {
                business.PageTokenIsValid = false;
            }

            await db.SaveChangesAsync(ct);

            return Result<PostResponse>.Success(ToResponse(post));
        }

        post.Status = PostStatus.Published;
        post.ExternalPostId = result.ExternalPostId;
        post.PublishedAtUtc = DateTimeOffset.UtcNow;
        post.FailureReason = null;

        db.MetaPermissionUsages.Add(new MetaPermissionUsage
        {
            BusinessId = businessId,
            Permission = "pages_manage_posts",
            Endpoint = nameof(PostService) + "." + nameof(PublishAsync),
            OccurredAtUtc = post.PublishedAtUtc.Value,
        });

        await db.SaveChangesAsync(ct);

        return Result<PostResponse>.Success(ToResponse(post));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<bool>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == id, ct);

        if (post is null)
        {
            return Result<bool>.Failure(ResultError.NotFound, "Post not found.");
        }

        if (post.Status is PostStatus.Published)
        {
            return Result<bool>.Failure(
                ResultError.Conflict,
                "This post is live on the Page. Delete it from Facebook first.");
        }

        await storage.DeleteAsync(post.RawImageUrl, ct);

        if (post.RefinedImageUrl is { } refined)
        {
            await storage.DeleteAsync(refined, ct);
        }

        db.Posts.Remove(post);
        await db.SaveChangesAsync(ct);

        return Result<bool>.Success(true);
    }

    public async Task<Result<PostResponse>> SetCommentAutoReplyAsync(
        Guid id,
        SetCommentAutoReplyRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is null)
        {
            return Result<PostResponse>.Failure(ResultError.Unauthorized, "No business is signed in.");
        }

        var post = await db.Posts.Include(p => p.Product).FirstOrDefaultAsync(p => p.Id == id, ct);

        if (post is null)
        {
            return Result<PostResponse>.Failure(ResultError.NotFound, "Post not found.");
        }

        post.CommentAutoReplyEnabled = request.Enabled;
        post.CommentAutoReplyInstructions = string.IsNullOrWhiteSpace(request.Instructions)
            ? null
            : request.Instructions.Trim();

        await db.SaveChangesAsync(ct);

        return Result<PostResponse>.Success(ToResponse(post));
    }

    private static string ContentTypeFor(string url) =>
        Path.GetExtension(url).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg",
        };

    private static string Compose(string caption, IReadOnlyList<string> hashtags)
    {
        var body = caption.Trim();

        if (hashtags.Count == 0)
        {
            return body;
        }

        var tags = hashtags
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => "#" + t.Trim().TrimStart('#').Replace(" ", string.Empty));

        return $"{body}\n\n{string.Join(' ', tags)}";
    }

    private static PostResponse ToResponse(Post post) => new()
    {
        Id = post.Id,
        ProductId = post.ProductId,
        ProductName = post.Product?.Name,
        RawImageUrl = post.RawImageUrl,
        RefinedImageUrl = post.RefinedImageUrl,
        ImageWasRefined = post.ImageWasRefined,
        GeneratedCaption = post.GeneratedCaption,
        FinalCaption = post.FinalCaption,
        Status = post.Status,
        Platform = post.Platform,
        ApprovedAtUtc = post.ApprovedAtUtc,
        PublishedAtUtc = post.PublishedAtUtc,
        ExternalPostId = post.ExternalPostId,
        FailureReason = post.FailureReason,
        CommentAutoReplyEnabled = post.CommentAutoReplyEnabled,
        CommentAutoReplyInstructions = post.CommentAutoReplyInstructions,
        CreatedAtUtc = post.CreatedAtUtc,
        UpdatedAtUtc = post.UpdatedAtUtc,
    };
}
