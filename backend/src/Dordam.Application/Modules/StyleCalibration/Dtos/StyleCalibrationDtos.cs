using System.ComponentModel.DataAnnotations;

namespace Dordam.Application.Modules.StyleCalibration.Dtos;

public class CalibrationQuestion
{
    public string Prompt { get; set; } = null!;
}

public class CalibrationAnswer
{
    [Required]
    [MaxLength(500)]
    public string Prompt { get; set; } = null!;

    [Required]
    [MaxLength(1000)]
    public string Answer { get; set; } = null!;

    /// <summary>Rough language tag — "bn", "en", or "banglish". Optional; left null if unsure.</summary>
    [MaxLength(16)]
    public string? Language { get; set; }
}

public class SubmitCalibrationRequest
{
    [Required]
    [MinLength(1)]
    public List<CalibrationAnswer> Answers { get; set; } = [];
}

public class CalibrationStatusResponse
{
    public DateTimeOffset? CalibratedAtUtc { get; set; }

    public int SampleCount { get; set; }
}
