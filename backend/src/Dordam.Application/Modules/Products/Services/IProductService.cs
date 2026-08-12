using Dordam.Application.Common.Models;
using Dordam.Application.Modules.Products.Dtos;
using Dordam.Domain.Enums;

namespace Dordam.Application.Modules.Products.Services;

public interface IProductService
{
    Task<Result<PagedResult<ProductResponse>>> ListAsync(
        int page,
        int pageSize,
        StockStatus? stockStatus,
        string? search,
        CancellationToken ct = default);

    Task<Result<ProductResponse>> GetAsync(Guid id, CancellationToken ct = default);

    Task<Result<ProductResponse>> CreateAsync(CreateProductRequest request, CancellationToken ct = default);

    Task<Result<ProductResponse>> UpdateAsync(Guid id, UpdateProductRequest request, CancellationToken ct = default);

    Task<Result<ProductResponse>> UpdateStockAsync(Guid id, UpdateStockRequest request, CancellationToken ct = default);

    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct = default);
}
