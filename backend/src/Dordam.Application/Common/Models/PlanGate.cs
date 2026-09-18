using Dordam.Domain.Enums;
using Dordam.Domain.Modules.Businesses;

namespace Dordam.Application.Common.Models;

/// <summary>
/// One place that decides what "this needs Pro" looks like as a <see cref="Result{T}"/>, so
/// every gated module returns the same error shape and the frontend can catch 402 once rather
/// than parsing a different message per module.
/// </summary>
public static class PlanGate
{
    /// <summary>Null if <paramref name="business"/> is on Pro; a ready-to-return failure if not.</summary>
    public static Result<T>? RequirePro<T>(Business business, string feature) =>
        business.PlanTier == PlanTier.Pro
            ? null
            : Result<T>.Failure(
                ResultError.PlanRequired,
                $"{feature} is a Pro feature. Upgrade your plan to unlock it.");
}
