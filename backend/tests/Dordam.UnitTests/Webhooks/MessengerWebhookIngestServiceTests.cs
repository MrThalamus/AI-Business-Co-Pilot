using Dordam.Application.Common.Interfaces.Meta;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Inbox.Dtos;
using Dordam.Application.Modules.Inbox.Services;
using Dordam.Application.Modules.Webhooks.Dtos;
using Dordam.Application.Modules.Webhooks.Handlers;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Dordam.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dordam.UnitTests.Webhooks;

/// <summary>
/// MessengerWebhookIngestService against an in-memory SQLite DbContext. The thing this pins down
/// most: a real customer name is looked up and stored when Meta returns one, the conversation is
/// never left with a fake or placeholder name when Meta returns nothing, and a thread whose first
/// lookup came back empty heals itself on a later message rather than staying blank forever.
/// </summary>
public class MessengerWebhookIngestServiceTests : IDisposable
{
    private static readonly Guid BusinessId = Guid.CreateVersion7();
    private const string PageId = "page-a";

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly DordamDbContext _db;
    private readonly FakeMessengerProfileClient _profileClient = new();
    private readonly FakeInboxService _inbox = new();
    private readonly MessengerWebhookIngestService _service;

    public MessengerWebhookIngestServiceTests()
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
            EncryptedPageAccessToken = "enc:page-token",
            PageTokenIsValid = true,
        });
        _db.SaveChanges();

        _service = new MessengerWebhookIngestService(
            _db, new FixedTenant(BusinessId), _inbox, new FakeTokenProtector(), _profileClient,
            NullLogger<MessengerWebhookIngestService>.Instance);
    }

    private static MetaWebhookEntry Entry(MetaMessagingEvent messaging) => new()
    {
        PageId = PageId,
        Messaging = [messaging],
    };

    private static MetaMessagingEvent Message(
        string senderId, string text, string? mid = null, bool isEcho = false) => new()
    {
        Sender = new MetaThreadParticipant { Id = senderId },
        Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        Message = new MetaMessageContent { Mid = mid, Text = text, IsEcho = isEcho },
    };

    [Fact]
    public async Task A_new_threads_real_name_is_looked_up_and_stored()
    {
        _profileClient.NextName = "Karim Hossain";

        await _service.IngestAsync(Entry(Message("psid-1", "Is this available?")));

        var conversation = await _db.Conversations.AsNoTracking()
            .SingleAsync(c => c.CustomerExternalId == "psid-1");

        Assert.Equal("Karim Hossain", conversation.CustomerName);
        Assert.Equal(1, _profileClient.CallCount);
    }

    [Fact]
    public async Task A_missing_profile_leaves_the_name_null_not_a_placeholder()
    {
        // The ordinary outcome per Meta's own platform rules (no opt-in yet, or the app lacking
        // Business Asset User Profile Access) — the message still ingests normally either way.
        _profileClient.NextName = null;

        await _service.IngestAsync(Entry(Message("psid-2", "Price koto?")));

        var conversation = await _db.Conversations.AsNoTracking()
            .SingleAsync(c => c.CustomerExternalId == "psid-2");

        Assert.Null(conversation.CustomerName);

        var message = await _db.Messages.AsNoTracking()
            .SingleAsync(m => m.ConversationId == conversation.Id);
        Assert.Equal("Price koto?", message.Text);
    }

    [Fact]
    public async Task A_thread_whose_first_lookup_came_back_empty_heals_on_a_later_message()
    {
        _profileClient.NextName = null;
        await _service.IngestAsync(Entry(Message("psid-3", "Hi")));

        var afterFirst = await _db.Conversations.AsNoTracking()
            .SingleAsync(c => c.CustomerExternalId == "psid-3");
        Assert.Null(afterFirst.CustomerName);

        _profileClient.NextName = "Rima Akter";
        await _service.IngestAsync(Entry(Message("psid-3", "Are you there?")));

        var afterSecond = await _db.Conversations.AsNoTracking()
            .SingleAsync(c => c.CustomerExternalId == "psid-3");
        Assert.Equal("Rima Akter", afterSecond.CustomerName);
        Assert.Equal(2, _profileClient.CallCount);
    }

    [Fact]
    public async Task A_thread_with_a_known_name_never_repeats_the_lookup()
    {
        // Cost-consciousness, not just correctness: once a name is found, ingest must not keep
        // spending a Graph call per message on a thread that already has one.
        _profileClient.NextName = "Karim Hossain";
        await _service.IngestAsync(Entry(Message("psid-4", "Hi")));

        _profileClient.NextName = "A Different Name";
        await _service.IngestAsync(Entry(Message("psid-4", "Still there?")));

        var conversation = await _db.Conversations.AsNoTracking()
            .SingleAsync(c => c.CustomerExternalId == "psid-4");

        Assert.Equal("Karim Hossain", conversation.CustomerName);
        Assert.Equal(1, _profileClient.CallCount);
    }

    [Fact]
    public async Task An_echo_event_is_skipped_and_never_treated_as_an_inbound_message()
    {
        await _service.IngestAsync(Entry(Message("psid-5", "This is an owner reply.", isEcho: true)));

        Assert.False(await _db.Conversations.AnyAsync(c => c.CustomerExternalId == "psid-5"));
        Assert.Equal(0, _profileClient.CallCount);
    }

    [Fact]
    public async Task A_redelivered_message_is_not_stored_twice()
    {
        var entry = Entry(Message("psid-6", "Hello", mid: "mid-1"));

        await _service.IngestAsync(entry);
        await _service.IngestAsync(entry);

        var count = await _db.Messages.CountAsync(m => m.ExternalMessageId == "mid-1");
        Assert.Equal(1, count);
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

    private sealed class FakeTokenProtector : ITokenProtector
    {
        public string Protect(string plaintext) => $"enc:{plaintext}";

        public string? Unprotect(string ciphertext) =>
            ciphertext.StartsWith("enc:", StringComparison.Ordinal) ? ciphertext[4..] : null;
    }

    private sealed class FakeMessengerProfileClient : IMessengerProfileClient
    {
        public string? NextName { get; set; }

        public int CallCount { get; private set; }

        public Task<string?> GetUserNameAsync(
            string customerExternalId, string pageAccessToken, CancellationToken ct = default)
        {
            CallCount++;

            return Task.FromResult(NextName);
        }
    }

    /// <summary>
    /// Only GenerateDraftAsync is ever reached by this service — the real drafting/negotiation
    /// logic is InboxServiceTests' job, not this file's.
    /// </summary>
    private sealed class FakeInboxService : IInboxService
    {
        public Task<Result<ConversationResponse>> GenerateDraftAsync(
            Guid id, string? language = null, CancellationToken ct = default) =>
            Task.FromResult(Result<ConversationResponse>.Success(new ConversationResponse()));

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
