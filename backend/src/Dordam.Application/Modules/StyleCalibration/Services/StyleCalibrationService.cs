using Dordam.Application.Common.Interfaces.Persistence;
using Dordam.Application.Common.Interfaces.Security;
using Dordam.Application.Common.Models;
using Dordam.Application.Modules.StyleCalibration.Dtos;
using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;
using Microsoft.EntityFrameworkCore;

namespace Dordam.Application.Modules.StyleCalibration.Services;

public class StyleCalibrationService(IDordamDbContext db, ITenantProvider tenant)
    : IStyleCalibrationService
{
    /// <summary>
    /// Short on purpose — this is a one-time, few-minute step, not a survey. Chosen to cover the
    /// situations replies and captions actually come up in: greeting, price, availability,
    /// declining a discount, and closing a sale.
    /// </summary>
    private static readonly IReadOnlyList<CalibrationQuestion> Questions =
    [
        new() { Prompt = "How do you usually greet a customer who messages you first?" },
        new() { Prompt = "A customer asks \"is this available?\" — how do you answer?" },
        new() { Prompt = "How do you tell a customer the price, in your own words?" },
        new() { Prompt = "A customer asks for a discount you can't give — how do you say no?" },
        new() { Prompt = "How do you confirm an order and ask for delivery details?" },
    ];

    public IReadOnlyList<CalibrationQuestion> GetQuestions() => Questions;

    public async Task<Result<CalibrationStatusResponse>> GetStatusAsync(
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<CalibrationStatusResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var business = await db.Businesses.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<CalibrationStatusResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var sampleCount = await db.OwnerStyleSamples.AsNoTracking()
            .CountAsync(s => s.Source == StyleSampleSource.CalibrationAnswer, ct);

        return Result<CalibrationStatusResponse>.Success(new CalibrationStatusResponse
        {
            CalibratedAtUtc = business.StyleCalibratedAtUtc,
            SampleCount = sampleCount,
        });
    }

    public async Task<Result<CalibrationStatusResponse>> SubmitAsync(
        SubmitCalibrationRequest request,
        CancellationToken ct = default)
    {
        if (tenant.BusinessId is not { } businessId)
        {
            return Result<CalibrationStatusResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var business = await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, ct);

        if (business is null)
        {
            return Result<CalibrationStatusResponse>.Failure(
                ResultError.Unauthorized, "No business is signed in.");
        }

        var existing = await db.OwnerStyleSamples
            .Where(s => s.Source == StyleSampleSource.CalibrationAnswer)
            .ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;

        foreach (var answer in request.Answers)
        {
            var prompt = answer.Prompt.Trim();

            // Re-running calibration replaces the previous answer to the same question rather
            // than accumulating a growing pile of old and new answers that could pull the voice
            // in different directions.
            var match = existing.FirstOrDefault(s => s.Prompt == prompt);

            if (match is not null)
            {
                match.SampleText = answer.Answer.Trim();
                match.Language = answer.Language;
                match.CapturedAtUtc = now;
            }
            else
            {
                db.OwnerStyleSamples.Add(new OwnerStyleSample
                {
                    BusinessId = businessId,
                    Source = StyleSampleSource.CalibrationAnswer,
                    Prompt = prompt,
                    SampleText = answer.Answer.Trim(),
                    Language = answer.Language,
                    CapturedAtUtc = now,
                });
            }
        }

        business.StyleCalibratedAtUtc = now;

        await db.SaveChangesAsync(ct);

        var sampleCount = await db.OwnerStyleSamples.AsNoTracking()
            .CountAsync(s => s.Source == StyleSampleSource.CalibrationAnswer, ct);

        return Result<CalibrationStatusResponse>.Success(new CalibrationStatusResponse
        {
            CalibratedAtUtc = business.StyleCalibratedAtUtc,
            SampleCount = sampleCount,
        });
    }
}
