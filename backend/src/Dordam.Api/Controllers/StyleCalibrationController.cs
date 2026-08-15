using Dordam.Application.Modules.StyleCalibration.Dtos;
using Dordam.Application.Modules.StyleCalibration.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dordam.Api.Controllers;

/// <summary>
/// The one-time voice calibration step. What this produces feeds both captions
/// (<c>PostService</c>) and DM drafts (<c>InboxService</c>) — it is the one thing that makes
/// either sound like the actual owner instead of a generic assistant.
/// </summary>
[Route("api/style-calibration")]
[Authorize]
public class StyleCalibrationController(IStyleCalibrationService calibration) : ApiControllerBase
{
    [HttpGet("questions")]
    [ProducesResponseType<IReadOnlyList<CalibrationQuestion>>(StatusCodes.Status200OK)]
    public IActionResult GetQuestions() => Ok(calibration.GetQuestions());

    [HttpGet("status")]
    [ProducesResponseType<CalibrationStatusResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        var result = await calibration.GetStatusAsync(ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }

    [HttpPost("answers")]
    [ProducesResponseType<CalibrationStatusResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmitAnswers(
        SubmitCalibrationRequest request, CancellationToken ct)
    {
        var result = await calibration.SubmitAsync(request, ct);

        return result.IsSuccess ? Ok(result.Value) : Problem(result);
    }
}
