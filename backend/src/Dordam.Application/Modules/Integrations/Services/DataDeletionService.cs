using System.Security.Cryptography;
using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Modules.Integrations.Dtos;
using Dordam.Domain.Modules.Integrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dordam.Application.Modules.Integrations.Services;

/// <summary>
/// Meta's data deletion request, per <see cref="IDataDeletionService"/>'s class doc on why this
/// never touches the signed-request string itself.
///
/// This app has nothing asynchronous or queued about deletion: the only thing tied to a Facebook
/// identity is the Page connection on <see cref="Domain.Modules.Businesses.Business"/>, and
/// clearing it (<see cref="Domain.Modules.Businesses.Business.ClearFacebookConnection"/>) is a
/// single, immediate update. A request completes in the same call that accepts it.
/// </summary>
public class DataDeletionService(
    IDordamDbContext db, TimeProvider clock, ILogger<DataDeletionService> logger) : IDataDeletionService
{
    public async Task<DataDeletionAcceptedResult> RequestDeletionAsync(
        string facebookUserId, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();

        // Unfiltered, same as every other query against Business — there is no resolved tenant on
        // this anonymous path to filter by even if the entity carried one.
        var business = await db.Businesses.FirstOrDefaultAsync(
            b => b.FacebookUserId == facebookUserId, ct);

        if (business is not null)
        {
            business.ClearFacebookConnection();

            logger.LogInformation(
                "Cleared the Facebook connection for business {BusinessId} on a data deletion request.",
                business.Id);
        }
        else
        {
            // An ordinary outcome, not a failure: the Facebook user may never have connected a
            // Page here, or already disconnected one. Meta still expects a completed response.
            logger.LogInformation("Received a data deletion request for an unconnected Facebook user.");
        }

        var confirmationCode = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

        db.DataDeletionRequests.Add(new DataDeletionRequest
        {
            ConfirmationCode = confirmationCode,
            FacebookUserId = facebookUserId,
            BusinessId = business?.Id,
            RequestedAtUtc = now,
            CompletedAtUtc = now,
        });

        await db.SaveChangesAsync(ct);

        return new DataDeletionAcceptedResult(confirmationCode);
    }

    public async Task<DataDeletionStatusResponse?> GetStatusAsync(
        string confirmationCode, CancellationToken ct = default)
    {
        var request = await db.DataDeletionRequests.AsNoTracking()
            .FirstOrDefaultAsync(r => r.ConfirmationCode == confirmationCode, ct);

        return request is null
            ? null
            : new DataDeletionStatusResponse(
                request.ConfirmationCode,
                request.CompletedAtUtc is not null,
                request.RequestedAtUtc,
                request.CompletedAtUtc);
    }
}
