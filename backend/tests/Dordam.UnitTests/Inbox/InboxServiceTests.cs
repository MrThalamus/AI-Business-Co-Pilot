using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Inbox.Dtos;
using Dordam.Application.Modules.Inbox.Services;
using Dordam.Application.Modules.Negotiations.Dtos;
using Dordam.Application.Modules.Negotiations.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Dordam.UnitTests.Inbox;

/// <summary>
/// InboxService, run against an in-memory SQLite DbContext so the real tenant filters and status
/// transitions are exercised rather than mocked — the same technique PostApprovalTests and
/// FacebookConnectTests already use. The two things this pins down: a conversation only ever
/// reaches a real customer through an explicit SendReplyAsync call, and one business can never
/// see or act on another's threads.
/// </summary>
public class InboxServiceTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();
    private static readonly Guid BusinessB = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;

    // Used for setup/seeding and for assertions, which is why it is fixed to BusinessA — every
    // seed helper takes an explicit businessId and Add() is not filtered, so which tenant this
    // instance itself carries only matters for the direct read-back assertions, which all target
    // BusinessA data.
    private readonly DordamDbContext _db;

    private readonly FakeDrafter _drafter = new();
    private readonly FakeMessenger _messenger = new();
    private readonly FakeNegotiationService _negotiations = new();

    public InboxServiceTests()
    {
        _connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<DordamDbContext>()
            .UseSqlite(_connection)
            .Options;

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
                NegotiationEnabled = true,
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

    /// <summary>
    /// A fresh DbContext per call, matching the acting tenant. DordamDbContext's global query
    /// filter closes over the ITenantProvider passed at construction — it is not re-evaluated per
    /// call — so reusing one context across "acting as business A" and "acting as business B"
    /// would silently keep filtering as whichever tenant built it, the same as a real request
    /// scope gets its own DbContext instance built from that request's own resolved tenant.
    /// </summary>
    private InboxService CreateService(Guid? tenantId)
    {
        var db = new DordamDbContext(_options, new FixedTenant(tenantId));

        return new InboxService(
            db, new FixedTenant(tenantId), _drafter, _messenger, new FakeTokenProtector(), _negotiations);
    }

    private async Task<Guid> SeedConversationWithInboundMessageAsync(
        Guid businessId, string text = "Is this available?")
    {
        var conversation = new Conversation
        {
            BusinessId = businessId,
            Platform = SocialPlatform.Facebook,
            ExternalThreadId = "psid-1",
            CustomerExternalId = "psid-1",
            Status = ConversationStatus.Open,
        };

        _db.Conversations.Add(conversation);

        _db.Messages.Add(new Message
        {
            BusinessId = businessId,
            Conversation = conversation,
            Direction = MessageDirection.Inbound,
            Author = MessageAuthor.Customer,
            Text = text,
            SentAtUtc = DateTimeOffset.UtcNow,
        });

        await _db.SaveChangesAsync();

        return conversation.Id;
    }

    private async Task<Guid> SeedNegotiableConversationAsync(
        Guid businessId, bool productNegotiationEnabled = true, decimal? priceFloor = 800m)
    {
        var product = new Product
        {
            BusinessId = businessId,
            Name = "Jamdani Saree",
            Price = 1000m,
            PriceFloor = priceFloor,
            NegotiationEnabled = productNegotiationEnabled,
            StockStatus = StockStatus.InStock,
            StockQuantity = 5,
        };

        var conversation = new Conversation
        {
            BusinessId = businessId,
            Platform = SocialPlatform.Facebook,
            ExternalThreadId = "psid-1",
            CustomerExternalId = "psid-1",
            Product = product,
            Status = ConversationStatus.Open,
        };

        _db.Products.Add(product);
        _db.Conversations.Add(conversation);

        _db.Messages.Add(new Message
        {
            BusinessId = businessId,
            Conversation = conversation,
            Direction = MessageDirection.Inbound,
            Author = MessageAuthor.Customer,
            Text = "Can you do 700 taka?",
            SentAtUtc = DateTimeOffset.UtcNow,
        });

        await _db.SaveChangesAsync();

        return conversation.Id;
    }

    // --- draft generation ----------------------------------------------------------------

    [Fact]
    public async Task Generating_a_draft_caches_the_reply_and_confidence()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA);
        _drafter.Next = new ReplyDraftResult
        {
            Reply = "Yes, it's in stock!",
            Confidence = 0.9,
            RequiresEscalation = false,
        };

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.True(result.IsSuccess);
        Assert.Equal("Yes, it's in stock!", result.Value!.SuggestedReply);
        Assert.Equal(0.9, result.Value.DraftConfidence);
        Assert.NotNull(result.Value.DraftGeneratedAtUtc);
        Assert.False(result.Value.RequiresOwnerAttention);
        Assert.Equal(ConversationStatus.AwaitingOwner, result.Value.Status);
    }

    [Fact]
    public async Task An_explicit_escalation_flag_sets_owner_attention_and_status()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA, "I want a refund");
        _drafter.Next = new ReplyDraftResult
        {
            Reply = "I'll have the owner look into this.",
            Confidence = 0.95,
            RequiresEscalation = true,
            EscalationReason = "Refund request.",
        };

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.True(result.Value!.RequiresOwnerAttention);
        Assert.Equal("Refund request.", result.Value.EscalationReason);
        Assert.Equal(ConversationStatus.Escalated, result.Value.Status);
    }

    [Fact]
    public async Task Low_confidence_escalates_even_when_the_model_did_not_ask_for_it()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA);
        _drafter.Next = new ReplyDraftResult
        {
            Reply = "Maybe...",
            Confidence = 0.2,
            RequiresEscalation = false,
        };

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.True(result.Value!.RequiresOwnerAttention);
        Assert.Equal(ConversationStatus.Escalated, result.Value.Status);
    }

    [Fact]
    public async Task A_drafting_failure_leaves_the_previous_draft_intact()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA);
        _drafter.Next = new ReplyDraftResult { Reply = "First draft.", Confidence = 0.9 };
        await CreateService(BusinessA).GenerateDraftAsync(id);

        _drafter.ThrowOnNextCall = true;

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Unavailable, result.Error);

        // AsNoTracking: _db already tracks this row from seeding, and EF's identity map would
        // otherwise hand back that stale in-memory instance instead of re-reading what a separate
        // DbContext (the one CreateService built) actually committed.
        var stored = await _db.Conversations.AsNoTracking().FirstAsync(c => c.Id == id);
        Assert.Equal("First draft.", stored.SuggestedReply);
    }

    [Fact]
    public async Task Drafting_without_any_inbound_message_is_refused()
    {
        var conversation = new Conversation
        {
            BusinessId = BusinessA,
            Platform = SocialPlatform.Facebook,
            ExternalThreadId = "psid-empty",
            CustomerExternalId = "psid-empty",
            Status = ConversationStatus.Open,
        };

        _db.Conversations.Add(conversation);
        await _db.SaveChangesAsync();

        var result = await CreateService(BusinessA).GenerateDraftAsync(conversation.Id);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Validation, result.Error);
    }

    // --- negotiation delegation ------------------------------------------------------------

    [Fact]
    public async Task A_negotiation_flagged_draft_delegates_to_negotiation_service_and_caches_its_reply()
    {
        var id = await SeedNegotiableConversationAsync(BusinessA);
        _drafter.Next = new ReplyDraftResult
        {
            Reply = "",
            Confidence = 0.9,
            IsPriceNegotiation = true,
            CustomerOfferPrice = 700m,
        };
        _negotiations.Next = new NegotiationTurnResult(
            Guid.CreateVersion7(), "Accha, ৮৫০ taka dite pari.", false, null, NegotiationStatus.Active);

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, _negotiations.CallCount);
        Assert.Equal("Accha, ৮৫০ taka dite pari.", result.Value!.SuggestedReply);
        Assert.False(result.Value.RequiresOwnerAttention);
        Assert.Equal(ConversationStatus.AwaitingOwner, result.Value.Status);
    }

    [Fact]
    public async Task A_negotiation_result_requiring_escalation_flags_owner_attention()
    {
        var id = await SeedNegotiableConversationAsync(BusinessA);
        _drafter.Next = new ReplyDraftResult
        {
            Reply = "",
            Confidence = 0.9,
            IsPriceNegotiation = true,
            CustomerOfferPrice = 500m,
        };
        _negotiations.Next = new NegotiationTurnResult(
            Guid.CreateVersion7(),
            "Let me check with the owner.",
            true,
            "Customer offered below the floor.",
            NegotiationStatus.EscalatedBelowFloor);

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.True(result.Value!.RequiresOwnerAttention);
        Assert.Equal("Customer offered below the floor.", result.Value.EscalationReason);
        Assert.Equal(ConversationStatus.Escalated, result.Value.Status);
    }

    [Fact]
    public async Task A_negotiation_flag_on_a_product_with_negotiation_disabled_is_not_delegated()
    {
        // Defensive against a non-compliant model response: the product-level switch is off, so
        // even if IsPriceNegotiation somehow comes back true, this must not reach NegotiationService.
        var id = await SeedNegotiableConversationAsync(BusinessA, productNegotiationEnabled: false);
        _drafter.Next = new ReplyDraftResult
        {
            Reply = "Sorry, this one is fixed price.",
            Confidence = 0.9,
            IsPriceNegotiation = true,
            CustomerOfferPrice = 700m,
        };

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, _negotiations.CallCount);
        Assert.Equal("Sorry, this one is fixed price.", result.Value!.SuggestedReply);
    }

    // --- product identification from an unlinked DM ---------------------------------------

    [Fact]
    public async Task An_unlinked_conversation_offers_a_catalog_and_a_confident_match_links_and_redrafts()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA, "Ei jinis ta ki available?");

        var product = new Product { BusinessId = BusinessA, Name = "Blue Kurti", Price = 900m, StockStatus = StockStatus.InStock };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        _drafter.ThenReturn.Enqueue(new ReplyDraftResult
        {
            Reply = "Kon product er kotha bolchen, ektu bolben?",
            Confidence = 0.6,
            IdentifiedProductNumber = 1,
        });
        _drafter.ThenReturn.Enqueue(new ReplyDraftResult
        {
            Reply = "Ji, Blue Kurti ekhon stock e ache. Price ৳900.",
            Confidence = 0.95,
        });

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, _drafter.Requests.Count);
        Assert.NotNull(_drafter.Requests[0].Catalog);
        Assert.Null(_drafter.Requests[1].Catalog); // second call already has a real product, no catalog needed
        Assert.Equal(product.Id, result.Value!.ProductId);
        Assert.Equal("Blue Kurti", result.Value.ProductName);
        Assert.Equal("Ji, Blue Kurti ekhon stock e ache. Price ৳900.", result.Value.SuggestedReply);
    }

    [Fact]
    public async Task No_catalog_match_leaves_the_conversation_unlinked_and_keeps_the_first_draft()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA, "Kichu jiggasa korte chai.");

        _db.Products.Add(new Product { BusinessId = BusinessA, Name = "Blue Kurti", Price = 900m, StockStatus = StockStatus.InStock });
        await _db.SaveChangesAsync();

        _drafter.Next = new ReplyDraftResult
        {
            Reply = "Ji bolun, kivabe shahajjo korte pari?",
            Confidence = 0.7,
            IdentifiedProductNumber = null,
        };

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.True(result.IsSuccess);
        Assert.Single(_drafter.Requests); // no confident match — no second call
        Assert.Null(result.Value!.ProductId);
        Assert.Equal("Ji bolun, kivabe shahajjo korte pari?", result.Value.SuggestedReply);
    }

    [Fact]
    public async Task An_already_linked_conversation_is_never_offered_a_catalog()
    {
        // Negotiation disabled so this exercises only the identification path, not the
        // negotiation branch — the product being linked from the start is what matters here.
        var id = await SeedNegotiableConversationAsync(BusinessA, productNegotiationEnabled: false);

        _drafter.Next = new ReplyDraftResult { Reply = "reply", Confidence = 0.9 };

        await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.Null(_drafter.Requests[0].Catalog);
    }

    [Fact]
    public async Task An_out_of_range_identified_number_is_ignored_rather_than_crashing()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA);
        _db.Products.Add(new Product { BusinessId = BusinessA, Name = "Blue Kurti", Price = 900m, StockStatus = StockStatus.InStock });
        await _db.SaveChangesAsync();

        _drafter.Next = new ReplyDraftResult
        {
            Reply = "fallback reply",
            Confidence = 0.8,
            IdentifiedProductNumber = 99, // far beyond the 1-product catalog
        };

        var result = await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.True(result.IsSuccess);
        Assert.Single(_drafter.Requests);
        Assert.Null(result.Value!.ProductId);
    }

    // --- sending -------------------------------------------------------------------------

    [Fact]
    public async Task Sending_creates_an_outbound_owner_approved_message_and_reopens_the_thread()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA);
        _messenger.NextResult = new SendMessageResult(true, "mid.1", null, false);

        var result = await CreateService(BusinessA)
            .SendReplyAsync(id, new SendReplyRequest { Text = "Yes, available!" });

        Assert.True(result.IsSuccess);
        Assert.False(result.Value!.RequiresOwnerAttention);
        Assert.Equal(ConversationStatus.Open, result.Value.Status);

        var sent = await _db.Messages.FirstAsync(
            m => m.ConversationId == id && m.Direction == MessageDirection.Outbound);

        Assert.Equal(MessageAuthor.Owner, sent.Author);
        Assert.True(sent.OwnerApproved);
        Assert.Equal("mid.1", sent.ExternalMessageId);
    }

    [Fact]
    public async Task Sending_the_exact_cached_draft_is_recorded_as_ai_generated()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA);
        _drafter.Next = new ReplyDraftResult { Reply = "Yes, in stock!", Confidence = 0.9 };
        await CreateService(BusinessA).GenerateDraftAsync(id);

        _messenger.NextResult = new SendMessageResult(true, "mid.2", null, false);
        await CreateService(BusinessA)
            .SendReplyAsync(id, new SendReplyRequest { Text = "Yes, in stock!" });

        var sent = await _db.Messages.FirstAsync(
            m => m.ConversationId == id && m.Direction == MessageDirection.Outbound);

        Assert.True(sent.IsAiGenerated);
    }

    [Fact]
    public async Task Sending_edited_text_is_not_recorded_as_ai_generated()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA);
        _drafter.Next = new ReplyDraftResult { Reply = "Yes, in stock!", Confidence = 0.9 };
        await CreateService(BusinessA).GenerateDraftAsync(id);

        _messenger.NextResult = new SendMessageResult(true, "mid.3", null, false);
        await CreateService(BusinessA)
            .SendReplyAsync(id, new SendReplyRequest { Text = "Yes it is, and free delivery too!" });

        var sent = await _db.Messages.FirstAsync(
            m => m.ConversationId == id && m.Direction == MessageDirection.Outbound);

        Assert.False(sent.IsAiGenerated);
    }

    [Fact]
    public async Task Sending_to_an_escalated_conversation_is_not_blocked()
    {
        // The owner replying to their own flagged thread must never be refused — suggest-only
        // already guarantees the AI itself never sends autonomously.
        var id = await SeedConversationWithInboundMessageAsync(BusinessA, "I want a refund");
        _drafter.Next = new ReplyDraftResult
        {
            Reply = "placeholder", Confidence = 0.9, RequiresEscalation = true,
        };
        await CreateService(BusinessA).GenerateDraftAsync(id);

        Assert.Equal(
            ConversationStatus.Escalated,
            (await _db.Conversations.AsNoTracking().FirstAsync(c => c.Id == id)).Status);

        _messenger.NextResult = new SendMessageResult(true, "mid.4", null, false);
        var result = await CreateService(BusinessA)
            .SendReplyAsync(id, new SendReplyRequest { Text = "I'll sort out your refund personally." });

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_rejected_token_flips_page_token_is_valid_and_fails_the_send()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA);
        _messenger.NextResult = new SendMessageResult(false, null, "Token expired", true);

        var result = await CreateService(BusinessA)
            .SendReplyAsync(id, new SendReplyRequest { Text = "Hello" });

        Assert.False(result.IsSuccess);

        var business = await _db.Businesses.AsNoTracking().FirstAsync(b => b.Id == BusinessA);
        Assert.False(business.PageTokenIsValid);
    }

    [Fact]
    public async Task Sending_without_a_connected_page_is_refused()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessB);

        var result = await CreateService(BusinessB)
            .SendReplyAsync(id, new SendReplyRequest { Text = "Hello" });

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultError.Validation, result.Error);
    }

    // --- tenant isolation ------------------------------------------------------------------

    [Fact]
    public async Task A_business_cannot_read_or_act_on_another_businesss_conversation()
    {
        var id = await SeedConversationWithInboundMessageAsync(BusinessA);

        var getResult = await CreateService(BusinessB).GetAsync(id);
        Assert.False(getResult.IsSuccess);
        Assert.Equal(ResultError.NotFound, getResult.Error);

        var draftResult = await CreateService(BusinessB).GenerateDraftAsync(id);
        Assert.False(draftResult.IsSuccess);
        Assert.Equal(ResultError.NotFound, draftResult.Error);

        var sendResult = await CreateService(BusinessB)
            .SendReplyAsync(id, new SendReplyRequest { Text = "Hello" });
        Assert.False(sendResult.IsSuccess);
        Assert.Equal(ResultError.NotFound, sendResult.Error);

        var listResult = await CreateService(BusinessB).ListAsync(1, 20, null, null);
        Assert.True(listResult.IsSuccess);
        Assert.Empty(listResult.Value!.Items);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    // --- test doubles ------------------------------------------------------------------------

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

    private sealed class FakeDrafter : IReplyDrafter
    {
        public ReplyDraftResult Next { get; set; } = new() { Reply = "default", Confidence = 0.9 };

        /// <summary>
        /// Dequeued in order before falling back to <see cref="Next"/> — lets a test script the
        /// two-call product-identification sequence (identification-only, then the real re-draft)
        /// without every other single-call test needing to know this queue exists.
        /// </summary>
        public Queue<ReplyDraftResult> ThenReturn { get; } = new();

        public List<ReplyDraftRequest> Requests { get; } = [];

        public bool ThrowOnNextCall { get; set; }

        public Task<ReplyDraftResult> DraftAsync(
            ReplyDraftRequest request, CancellationToken ct = default)
        {
            Requests.Add(request);

            if (ThrowOnNextCall)
            {
                ThrowOnNextCall = false;

                throw new InvalidOperationException("Simulated provider failure.");
            }

            return Task.FromResult(ThenReturn.Count > 0 ? ThenReturn.Dequeue() : Next);
        }
    }

    private sealed class FakeMessenger : IMessengerClient
    {
        public SendMessageResult NextResult { get; set; } = new(true, "mid.default", null, false);

        public Task<SendMessageResult> SendTextMessageAsync(
            SendMessageRequest request, CancellationToken ct = default) =>
            Task.FromResult(NextResult);
    }

    /// <summary>
    /// NegotiationServiceTests covers the real decision/curve logic — this fake only proves
    /// InboxService actually delegates to INegotiationService when the drafter flags a negotiation,
    /// and that whatever comes back becomes the cached draft, the same as an ordinary reply would.
    /// </summary>
    private sealed class FakeNegotiationService : INegotiationService
    {
        public NegotiationTurnResult Next { get; set; } = new(
            Guid.CreateVersion7(), "default negotiation reply", false, null, NegotiationStatus.Active);

        public int CallCount { get; private set; }

        public Task<NegotiationTurnResult> ProcessOfferAsync(
            Business business,
            Product product,
            Guid conversationId,
            string customerExternalId,
            decimal? customerOfferPrice,
            IReadOnlyList<string> ownerStyleSamples,
            string preferredLanguage,
            CancellationToken ct = default)
        {
            CallCount++;

            return Task.FromResult(Next);
        }

        public Task<Result<PagedResult<NegotiationResponse>>> ListAsync(
            int page, int pageSize, NegotiationStatus? status, CancellationToken ct = default) =>
            throw new NotSupportedException("Not exercised by InboxServiceTests.");

        public Task<Result<NegotiationResponse>> GetAsync(Guid id, CancellationToken ct = default) =>
            throw new NotSupportedException("Not exercised by InboxServiceTests.");

        public Task<Result<NegotiationResponse>> ApproveAsync(
            Guid id, ApproveNegotiationRequest request, CancellationToken ct = default) =>
            throw new NotSupportedException("Not exercised by InboxServiceTests.");

        public Task<Result<NegotiationResponse>> RejectAsync(
            Guid id, RejectNegotiationRequest request, CancellationToken ct = default) =>
            throw new NotSupportedException("Not exercised by InboxServiceTests.");
    }
}
