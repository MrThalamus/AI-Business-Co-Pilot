using Dordam.Application.Common.Models;
using Dordam.Application.Modules.StyleCalibration.Dtos;

namespace Dordam.Application.Modules.StyleCalibration.Services;

/// <summary>
/// The one-time voice calibration step. What it produces — OwnerStyleSample rows — already has a
/// consumer: PostService pulls the 5 most recent for captions, and InboxService does the same for
/// DM drafts. This service exists only to populate that table; nothing here talks to an AI.
/// </summary>
public interface IStyleCalibrationService
{
    /// <summary>A short, fixed list — not stored in the database, nothing to manage.</summary>
    IReadOnlyList<CalibrationQuestion> GetQuestions();

    Task<Result<CalibrationStatusResponse>> GetStatusAsync(CancellationToken ct = default);

    Task<Result<CalibrationStatusResponse>> SubmitAsync(
        SubmitCalibrationRequest request,
        CancellationToken ct = default);
}
