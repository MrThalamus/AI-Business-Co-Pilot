using Dordam.Application.Ai.Contracts;
using Dordam.Application.Common.Interfaces.Ai;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Negotiations.Dtos;
using Dordam.Application.Modules.Negotiations.Services;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Domain.Modules.Catalog;
using Dordam.Domain.Modules.Conversations;
using Dordam.Domain.Modules.Negotiations;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dordam.UnitTests.Negotiations;

/// <summary>
/// NegotiationService, run against an in-memory SQLite DbContext. The thing this pins down most:
/// the floor is a hard bound enforced in code — an offer at/above it always accepts immediately,
/// an offer below it always escalates immediately, regardless of round count, and the concession
/// curve used when no number is given never produces an offer below the floor.
/// </summary>
public class NegotiationServiceTests : IDisposable
{
    private static readonly Guid BusinessA = Guid.CreateVersion7();
    private static readonly Guid BusinessB = Guid.CreateVersion7();

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DbContextOptions<DordamDbContext> _options;
    private readonly DordamDbContext _db;
    private readonly FakeDrafter _drafter = new();

    public NegotiationServiceTests()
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
                NegotiationEnabled = true,
                PlanTier = PlanTier.Pro,
            },
            new Business
            {
                Id = BusinessB,
                Email = "b@shop.com.bd",
                PasswordHash = "x",
                OwnerName = "Owner B",
                BusinessName = "Shop B",
                NegotiationEnabled = true,
                PlanTier = PlanTier.Pro,
            });

        _db.SaveChanges();
    }

    private NegotiationService CreateService(Guid? tenantId)
    {
        var db = new DordamDbContext(_options, new FixedTenant(tenantId));

        return new NegotiationService(
            db, new FixedTenant(tenantId), _drafter, NullLogger<NegotiationService>.Instance);
    }

    private async Task<(Product Product, Conversation Conversation)> SeedNegotiableProductAsync(
        Guid businessId, decimal price = 1000m, decimal? priceFloor = 800m)
    {
        var product = new Product
        {
            BusinessId = businessId,
            Name = "Jamdani Saree",
            Price = price,
            PriceFloor = priceFloor,
            NegotiationEnabled = true,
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
        await _db.SaveChangesAsync();

        return (product, conversation);
    }

    private Business GetBusiness(Guid businessId) => _db.Businesses.Single(b => b.Id == businessId);

    [Fact]
    public async Task An_offer_at_or_above_the_floor_is_a_pending_decision_not_yet_a_closed_deal()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var result = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 850m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        Assert.False(result.RequiresEscalation);
        Assert.Equal(NegotiationStatus.PendingAcceptance, result.Status);

        var saved = await _db.Negotiations.SingleAsync(n => n.Id == result.NegotiationId);
        Assert.Equal(850m, saved.AgreedPrice);
        Assert.Null(saved.ClosedAtUtc);
    }

    [Fact]
    public async Task An_offer_exactly_at_the_floor_is_pending_not_escalated()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA, price: 1000m, priceFloor: 800m);
        var service = CreateService(BusinessA);

        var result = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 800m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        Assert.False(result.RequiresEscalation);
        Assert.Equal(NegotiationStatus.PendingAcceptance, result.Status);

        var saved = await _db.Negotiations.SingleAsync(n => n.Id == result.NegotiationId);
        Assert.Equal(800m, saved.AgreedPrice);
    }

    [Fact]
    public async Task FinalizePendingAcceptance_promotes_a_pending_session_to_a_closed_agreed_deal()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var offer = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 850m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        Assert.Equal(NegotiationStatus.PendingAcceptance, offer.Status);

        var finalized = await service.FinalizePendingAcceptanceAsync(conversation.Id);

        Assert.True(finalized);

        var saved = await _db.Negotiations.SingleAsync(n => n.Id == offer.NegotiationId);
        Assert.Equal(NegotiationStatus.AgreedWithinBounds, saved.Status);
        Assert.Equal(850m, saved.AgreedPrice);
        Assert.NotNull(saved.ClosedAtUtc);
    }

    [Fact]
    public async Task FinalizePendingAcceptance_is_a_no_op_when_nothing_is_pending()
    {
        var (_, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var finalized = await service.FinalizePendingAcceptanceAsync(conversation.Id);

        Assert.False(finalized);
    }

    [Fact]
    public async Task An_offer_one_paisa_below_the_floor_escalates_not_accepts()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA, price: 1000m, priceFloor: 800m);
        var service = CreateService(BusinessA);

        var result = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 799.99m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        Assert.True(result.RequiresEscalation);
        Assert.Equal(NegotiationStatus.EscalatedBelowFloor, result.Status);

        var saved = await _db.Negotiations.SingleAsync(n => n.Id == result.NegotiationId);
        Assert.Null(saved.AgreedPrice);
    }

    [Fact]
    public async Task An_offer_above_list_price_agrees_at_list_price_not_the_offer()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA, price: 1000m);
        var service = CreateService(BusinessA);

        var result = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 5000m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        var saved = await _db.Negotiations.SingleAsync(n => n.Id == result.NegotiationId);
        Assert.Equal(1000m, saved.AgreedPrice);
    }

    [Fact]
    public async Task An_offer_below_the_floor_escalates_immediately_on_round_one()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var result = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 500m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        Assert.True(result.RequiresEscalation);
        Assert.Equal(NegotiationStatus.EscalatedBelowFloor, result.Status);

        var saved = await _db.Negotiations.SingleAsync(n => n.Id == result.NegotiationId);
        Assert.Null(saved.AgreedPrice);
        Assert.NotNull(saved.EscalatedAtUtc);
    }

    [Fact]
    public async Task An_offer_below_the_floor_escalates_even_after_several_no_number_rounds()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        // Push for a discount with no number three times, then name a number below the floor.
        for (var i = 0; i < 3; i++)
        {
            await service.ProcessOfferAsync(
                GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: null,
                ownerStyleSamples: [], preferredLanguage: "banglish");
        }

        var result = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 500m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        Assert.True(result.RequiresEscalation);
        Assert.Equal(NegotiationStatus.EscalatedBelowFloor, result.Status);
    }

    [Fact]
    public async Task A_no_number_push_produces_increasing_concessions_that_never_go_below_the_floor()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA, price: 1000m, priceFloor: 800m);
        var service = CreateService(BusinessA);

        decimal? previousOffer = null;

        for (var i = 0; i < 6; i++)
        {
            await service.ProcessOfferAsync(
                GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: null,
                ownerStyleSamples: [], preferredLanguage: "banglish");

            // AsNoTracking: _db is reused across every iteration of this loop, and without it EF's
            // change tracker would keep handing back the entity instance tracked on iteration 1
            // instead of refetching the row the service just updated through its own DbContext.
            var negotiation = await _db.Negotiations.AsNoTracking()
                .SingleAsync(n => n.ConversationId == conversation.Id);

            Assert.NotNull(negotiation.AiCounterOfferPrice);
            Assert.True(negotiation.AiCounterOfferPrice >= 800m, "Counter-offer must never go below the floor.");

            if (previousOffer.HasValue)
            {
                Assert.True(
                    negotiation.AiCounterOfferPrice <= previousOffer,
                    "Each round should hold or concede further, never move back up.");
            }

            previousOffer = negotiation.AiCounterOfferPrice;
        }

        // After enough rounds, the curve should be holding firm exactly at the floor.
        Assert.Equal(800m, previousOffer);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ComputeNextCounterOffer_concedes_within_bounds_and_is_not_final_before_the_capped_round(
        int round)
    {
        var (offer, isFinal) = NegotiationService.ComputeNextCounterOffer(round, 1000m, 800m);

        Assert.True(offer >= 800m);
        Assert.True(offer <= 1000m);
        Assert.False(isFinal);
    }

    [Fact]
    public void ComputeNextCounterOffer_holds_firm_at_the_floor_from_the_capped_round_onward()
    {
        var (offerAtCap, isFinalAtCap) = NegotiationService.ComputeNextCounterOffer(2, 1000m, 800m);
        var (offerPastCap, isFinalPastCap) = NegotiationService.ComputeNextCounterOffer(50, 1000m, 800m);

        Assert.Equal(800m, offerAtCap);
        Assert.True(isFinalAtCap);
        Assert.Equal(800m, offerPastCap);
        Assert.True(isFinalPastCap);
    }

    [Fact]
    public void ComputeNextCounterOffer_returns_the_floor_when_there_is_no_gap()
    {
        var (offer, isFinal) = NegotiationService.ComputeNextCounterOffer(0, 800m, 800m);

        Assert.Equal(800m, offer);
        Assert.True(isFinal);
    }

    [Fact]
    public async Task A_new_price_ask_after_a_terminal_status_opens_a_fresh_session_not_the_closed_one()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var first = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 850m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        Assert.Equal(NegotiationStatus.PendingAcceptance, first.Status);

        var second = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 820m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        Assert.NotEqual(first.NegotiationId, second.NegotiationId);

        var count = await _db.Negotiations.CountAsync(n => n.ConversationId == conversation.Id);
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task A_repeated_no_number_push_reuses_the_same_active_session()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var first = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: null,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        var second = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: null,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        Assert.Equal(first.NegotiationId, second.NegotiationId);

        var saved = await _db.Negotiations.SingleAsync(n => n.Id == first.NegotiationId);
        Assert.Equal(2, saved.RoundCount);
    }

    [Fact]
    public async Task GetAsync_exposes_the_snapshot_floor_actually_enforced_not_the_products_live_floor()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA, price: 1000m, priceFloor: 800m);
        var service = CreateService(BusinessA);

        var turn = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 850m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        // The owner edits the product's floor after the negotiation opened — the response must
        // keep showing what was actually enforced (800), not this new value, or the UI can show an
        // offer as "below floor" against a number that was never the real bound.
        product.PriceFloor = 950m;
        await _db.SaveChangesAsync();

        var result = await service.GetAsync(turn.NegotiationId);

        Assert.True(result.IsSuccess);
        Assert.Equal(800m, result.Value!.Floor);
    }

    [Fact]
    public async Task ListAsync_only_returns_the_acting_tenants_own_negotiations()
    {
        var (productA, conversationA) = await SeedNegotiableProductAsync(BusinessA);
        var (productB, conversationB) = await SeedNegotiableProductAsync(BusinessB);

        await CreateService(BusinessA).ProcessOfferAsync(
            GetBusiness(BusinessA), productA, conversationA.Id, "psid-1", customerOfferPrice: 850m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        await CreateService(BusinessB).ProcessOfferAsync(
            GetBusiness(BusinessB), productB, conversationB.Id, "psid-2", customerOfferPrice: 850m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        var result = await CreateService(BusinessA).ListAsync(1, 20, status: null);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!.Items);
        Assert.Equal(productA.Id, result.Value.Items[0].ProductId);
    }

    [Fact]
    public async Task ApproveAsync_rejects_a_negotiation_that_is_not_currently_escalated()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var turn = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 850m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        var result = await service.ApproveAsync(turn.NegotiationId, new ApproveNegotiationRequest());

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task ApproveAsync_on_an_escalated_negotiation_agrees_at_the_customers_offer_by_default()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var turn = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 500m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        var result = await service.ApproveAsync(turn.NegotiationId, new ApproveNegotiationRequest());

        Assert.True(result.IsSuccess);
        Assert.Equal(NegotiationStatus.OwnerApproved, result.Value!.Status);
        Assert.Equal(500m, result.Value.AgreedPrice);

        var savedConversation = await _db.Conversations.SingleAsync(c => c.Id == conversation.Id);
        Assert.False(savedConversation.RequiresOwnerAttention);

        var metric = await _db.PilotInteractionMetrics.AsNoTracking().SingleAsync(m => m.BusinessId == BusinessA);
        Assert.Equal("accepted", metric.NegotiationOutcome);
        Assert.Null(metric.ConfidenceScore);
    }

    [Fact]
    public async Task ApproveAsync_with_a_custom_final_price_uses_that_price_not_the_customers_offer()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var turn = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 500m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        var result = await service.ApproveAsync(
            turn.NegotiationId, new ApproveNegotiationRequest { FinalPrice = 700m });

        Assert.True(result.IsSuccess);
        Assert.Equal(700m, result.Value!.AgreedPrice);
    }

    [Fact]
    public async Task RejectAsync_on_an_escalated_negotiation_clears_owner_attention_without_agreeing()
    {
        var (product, conversation) = await SeedNegotiableProductAsync(BusinessA);
        var service = CreateService(BusinessA);

        var turn = await service.ProcessOfferAsync(
            GetBusiness(BusinessA), product, conversation.Id, "psid-1", customerOfferPrice: 500m,
            ownerStyleSamples: [], preferredLanguage: "banglish");

        var result = await service.RejectAsync(turn.NegotiationId, new RejectNegotiationRequest());

        Assert.True(result.IsSuccess);
        Assert.Equal(NegotiationStatus.OwnerRejected, result.Value!.Status);
        Assert.Null(result.Value.AgreedPrice);

        var savedConversation = await _db.Conversations.SingleAsync(c => c.Id == conversation.Id);
        Assert.False(savedConversation.RequiresOwnerAttention);

        var metric = await _db.PilotInteractionMetrics.AsNoTracking().SingleAsync(m => m.BusinessId == BusinessA);
        Assert.Equal("rejected", metric.NegotiationOutcome);
    }

    [Fact]
    public async Task A_free_tier_business_is_blocked_from_every_negotiation_endpoint()
    {
        var freeBusinessId = Guid.CreateVersion7();

        _db.Businesses.Add(new Business
        {
            Id = freeBusinessId,
            Email = "free@shop.com.bd",
            PasswordHash = "x",
            OwnerName = "Free Owner",
            BusinessName = "Free Shop",
            NegotiationEnabled = true,
            PlanTier = PlanTier.Free,
        });

        await _db.SaveChangesAsync();

        var service = CreateService(freeBusinessId);

        var list = await service.ListAsync(1, 20, status: null);
        Assert.False(list.IsSuccess);
        Assert.Equal(ResultError.PlanRequired, list.Error);

        var get = await service.GetAsync(Guid.CreateVersion7());
        Assert.Equal(ResultError.PlanRequired, get.Error);

        var approve = await service.ApproveAsync(Guid.CreateVersion7(), new ApproveNegotiationRequest());
        Assert.Equal(ResultError.PlanRequired, approve.Error);

        var reject = await service.RejectAsync(Guid.CreateVersion7(), new RejectNegotiationRequest());
        Assert.Equal(ResultError.PlanRequired, reject.Error);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private sealed class FixedTenant(Guid? businessId) : ITenantProvider
    {
        public Guid? BusinessId { get; } = businessId;
    }

    private sealed class FakeDrafter : INegotiationDrafter
    {
        public Task<NegotiationPhraseResult> PhraseAsync(
            NegotiationPhraseRequest request, CancellationToken ct = default) =>
            Task.FromResult(new NegotiationPhraseResult
            {
                Reply = $"[{request.Decision}] {request.PriceToState:0.##}",
                Language = request.PreferredLanguage,
            });
    }
}
