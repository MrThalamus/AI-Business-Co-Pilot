using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Usage.Dtos;

namespace Dordam.Application.Modules.Usage.Services;

/// <summary>
/// Read-only view of the signed-in business's metered AI usage — the same counts
/// PostService.GenerateAsync and InboxService.GenerateDraftAsync check before acting, surfaced
/// so the frontend can show "X of N used" before a Free-tier caller ever hits the 402.
/// </summary>
public interface IUsageService
{
    Task<Result<UsageSummaryResponse>> GetSummaryAsync(CancellationToken ct = default);
}
