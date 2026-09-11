using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Demo.Dtos;

namespace Dordam.Application.Modules.Demo.Services;

public interface IDemoSeedService
{
    Task<Result<DemoSeedResponse>> SeedCommentsAsync(CancellationToken ct = default);
}
