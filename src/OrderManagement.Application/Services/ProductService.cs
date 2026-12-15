using OrderManagement.Application.DTOs;
using OrderManagement.Application.Interfaces;
using OrderManagement.Domain.Entities;
using OrderManagement.Domain.Exceptions;

namespace OrderManagement.Application.Services;

public class ProductService : IProductService
{
    private readonly IProductRepository _products;
    private readonly IUnitOfWork _uow;

    public ProductService(IProductRepository products, IUnitOfWork uow)
    {
        _products = products;
        _uow = uow;
    }

    public async Task<ProductResponse> CreateAsync(CreateProductRequest request, CancellationToken ct = default)
    {
        var sku = request.Sku.Trim().ToUpperInvariant();

        if (await _products.SkuExistsAsync(sku, ct))
            throw new ConflictException($"A product with SKU '{sku}' already exists.");

        var product = new Product
        {
            Sku = sku,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            Price = request.Price,
            StockQuantity = request.StockQuantity
        };

        await _products.AddAsync(product, ct);
        await _uow.SaveChangesAsync(ct);

        return product.ToResponse();
    }

    public async Task<IReadOnlyList<ProductResponse>> ListAsync(bool activeOnly, CancellationToken ct = default)
        => (await _products.ListAsync(activeOnly, ct)).Select(p => p.ToResponse()).ToList();

    public async Task<ProductResponse> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var product = await _products.GetByIdAsync(id, ct) ?? throw new NotFoundException("Product", id);
        return product.ToResponse();
    }

    public async Task<ProductResponse> UpdateStockAsync(int id, UpdateStockRequest request, CancellationToken ct = default)
    {
        var product = await _products.GetByIdAsync(id, ct) ?? throw new NotFoundException("Product", id);

        product.StockQuantity = request.StockQuantity;
        product.UpdatedAtUtc = DateTime.UtcNow;

        _products.Update(product);
        await _uow.SaveChangesAsync(ct);

        return product.ToResponse();
    }
}
