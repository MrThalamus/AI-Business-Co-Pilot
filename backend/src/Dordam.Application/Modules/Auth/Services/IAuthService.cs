using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Auth.Dtos;

namespace Dordam.Application.Modules.Auth.Services;

public interface IAuthService
{
    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);

    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>Reads the currently signed-in business, resolved from the token.</summary>
    Task<Result<BusinessProfileResponse>> GetCurrentAsync(CancellationToken ct = default);

    /// <summary>Updates the owner's default AI generation language.</summary>
    Task<Result<BusinessProfileResponse>> UpdatePreferredLanguageAsync(
        UpdatePreferredLanguageRequest request, CancellationToken ct = default);
}
