using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Demo.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Marketing;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.Demo.Services;

/// <summary>
/// Populates one post and a spread of comments — auto-replied, flagged for the owner, owner-
/// replied, ignored, and freshly received — for whichever business is signed in, so the
/// /comments dashboard has something to show instead of the empty state described in
/// getting-started.md. Scoped to the calling tenant only, and idempotent: a second call finds the
/// marker post and does nothing rather than duplicating rows.
/// </summary>
public class DemoSeedService(IDordamDbContext db, ITenantProvider tenant) : IDemoSeedService
{
    private const string DemoPostExternalId = "demo-post-jamdani-1";

    public async Task<Result<DemoSeedResponse>> SeedCommentsAsync(CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<DemoSeedResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var existingPost = await db.Posts.FirstOrDefaultAsync(
            p => p.BusinessId == businessId && p.ExternalPostId == DemoPostExternalId, ct);

        if (existingPost is not null)
        {
            return Result<DemoSeedResponse>.Success(new DemoSeedResponse
            {
                AlreadySeeded = true,
                PostId = existingPost.Id,
            });
        }

        var product = new Product
        {
            BusinessId = businessId,
            Name = "Jamdani Saree",
            Description = "Handwoven cotton Jamdani, red-and-white motif.",
            Price = 3000m,
            StockQuantity = 12,
            StockStatus = StockStatus.InStock,
        };

        var post = new Post
        {
            BusinessId = businessId,
            Product = product,
            RawImageUrl = "/uploads/demo/jamdani-saree.png",
            FinalCaption = "নতুন জামদানি শাড়ি এসেছে ৳3,000। অর্ডার করতে ইনবক্স করুন।",
            Status = PostStatus.Published,
            Platform = SocialPlatform.Facebook,
            ExternalPostId = DemoPostExternalId,
            PublishedAtUtc = DateTimeOffset.UtcNow.AddDays(-2),
            CommentAutoReplyEnabled = true,
        };

        var now = DateTimeOffset.UtcNow;

        List<Comment> comments =
        [
            new()
            {
                BusinessId = businessId,
                Post = post,
                Product = product,
                ExternalCommentId = "demo-comment-1",
                AuthorExternalId = "demo-karim",
                AuthorName = "Karim",
                Text = "price koto?",
                ReceivedAtUtc = now.AddHours(-6),
                Intent = CommentIntent.Price,
                IntentConfidence = 0.94,
                Status = CommentStatus.AutoReplied,
                SentReply = "Ji, ৳3000 — stock e ache!",
                WasAutoReplied = true,
                RepliedAtUtc = now.AddHours(-6).AddSeconds(4),
            },
            new()
            {
                BusinessId = businessId,
                Post = post,
                ExternalCommentId = "demo-comment-2",
                AuthorExternalId = "demo-nusrat",
                AuthorName = "Nusrat",
                Text = "Dhaka delivery hobe?",
                ReceivedAtUtc = now.AddHours(-5),
                Intent = CommentIntent.Delivery,
                IntentConfidence = 0.9,
                Status = CommentStatus.AutoReplied,
                SentReply = "Ji, Dhaka te 2-3 din e delivery hoy.",
                WasAutoReplied = true,
                RepliedAtUtc = now.AddHours(-5).AddSeconds(3),
            },
            new()
            {
                BusinessId = businessId,
                Post = post,
                Product = product,
                ExternalCommentId = "demo-comment-3",
                AuthorExternalId = "demo-rahim",
                AuthorName = "Rahim",
                Text = "L size ache?",
                ReceivedAtUtc = now.AddHours(-3),
                Intent = CommentIntent.Availability,
                IntentConfidence = 0.62,
                Status = CommentStatus.FlaggedForOwner,
                SuggestedReply = "Free size — ekhono confirm na hole check kore janai.",
            },
            new()
            {
                BusinessId = businessId,
                Post = post,
                ExternalCommentId = "demo-comment-4",
                AuthorExternalId = "demo-shirin",
                AuthorName = "Shirin",
                Text = "last order ta kharap chilo",
                ReceivedAtUtc = now.AddHours(-2),
                Intent = CommentIntent.Complaint,
                IntentConfidence = 0.88,
                Status = CommentStatus.FlaggedForOwner,
                SuggestedReply =
                    "Sorry to hear that — please inbox us the order details so we can fix this.",
            },
            new()
            {
                BusinessId = businessId,
                Post = post,
                ExternalCommentId = "demo-comment-5",
                AuthorExternalId = "demo-tanvir",
                AuthorName = "Tanvir",
                Text = "Cash on delivery ache?",
                ReceivedAtUtc = now.AddHours(-1),
                Intent = CommentIntent.Delivery,
                IntentConfidence = 0.85,
                Status = CommentStatus.OwnerReplied,
                SentReply = "Yes, COD available all over Bangladesh!",
                RepliedAtUtc = now.AddMinutes(-40),
            },
            new()
            {
                BusinessId = businessId,
                Post = post,
                ExternalCommentId = "demo-comment-6",
                AuthorExternalId = "demo-mim",
                AuthorName = "Mim",
                Text = "nice!",
                ReceivedAtUtc = now.AddMinutes(-20),
                Intent = CommentIntent.Other,
                IntentConfidence = 0.7,
                Status = CommentStatus.Ignored,
            },
            new()
            {
                BusinessId = businessId,
                Post = post,
                ExternalCommentId = "demo-comment-7",
                AuthorExternalId = "demo-arif",
                AuthorName = "Arif",
                Text = "Is this available in blue?",
                ReceivedAtUtc = now.AddMinutes(-5),
                Intent = CommentIntent.Unclassified,
                Status = CommentStatus.Received,
            },
        ];

        db.Products.Add(product);
        db.Posts.Add(post);
        db.Comments.AddRange(comments);

        await db.SaveChangesAsync(ct);

        return Result<DemoSeedResponse>.Success(new DemoSeedResponse
        {
            AlreadySeeded = false,
            PostId = post.Id,
            CommentsCreated = comments.Count,
        });
    }
}
