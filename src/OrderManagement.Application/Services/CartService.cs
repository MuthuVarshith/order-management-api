using OrderManagement.Application.DTOs;
using OrderManagement.Application.Interfaces;
using OrderManagement.Domain.Entities;
using OrderManagement.Domain.Exceptions;

namespace OrderManagement.Application.Services;

public class CartService : ICartService
{
    private readonly ICartRepository _cart;
    private readonly IProductRepository _products;
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _uow;

    public CartService(ICartRepository cart, IProductRepository products, ICustomerRepository customers, IUnitOfWork uow)
    {
        _cart = cart;
        _products = products;
        _customers = customers;
        _uow = uow;
    }

    public async Task<CartResponse> AddAsync(int customerId, AddToCartRequest request, CancellationToken ct = default)
    {
        _ = await _customers.GetByIdAsync(customerId, ct) ?? throw new NotFoundException("Customer", customerId);

        var product = await _products.GetByIdAsync(request.ProductId, ct)
            ?? throw new NotFoundException("Product", request.ProductId);

        if (!product.IsActive)
            throw new BusinessRuleException($"Product '{product.Name}' is not available for purchase.");

        var existing = await _cart.FindAsync(customerId, request.ProductId, ct);
        var totalRequested = (existing?.Quantity ?? 0) + request.Quantity;

        // Checked here for fast feedback; checked again under transaction at checkout, because
        // stock can change between adding to a cart and paying for it.
        if (totalRequested > product.StockQuantity)
            throw new InsufficientStockException(product.Name, totalRequested, product.StockQuantity);

        if (existing is null)
        {
            await _cart.AddAsync(new CartItem
            {
                CustomerId = customerId,
                ProductId = product.Id,
                Quantity = request.Quantity
            }, ct);
        }
        else
        {
            existing.Quantity = totalRequested;
            existing.UpdatedAtUtc = DateTime.UtcNow;
            _cart.Update(existing);
        }

        await _uow.SaveChangesAsync(ct);
        return await GetAsync(customerId, ct);
    }

    public async Task<CartResponse> GetAsync(int customerId, CancellationToken ct = default)
    {
        var items = await _cart.GetForCustomerAsync(customerId, ct);

        return new CartResponse
        {
            CustomerId = customerId,
            Items = items.Select(i => new CartItemResponse
            {
                Id = i.Id,
                ProductId = i.ProductId,
                ProductName = i.Product?.Name ?? string.Empty,
                UnitPrice = i.Product?.Price ?? 0m,
                Quantity = i.Quantity
            }).ToList()
        };
    }

    public async Task<CartResponse> RemoveAsync(int customerId, int productId, CancellationToken ct = default)
    {
        var item = await _cart.FindAsync(customerId, productId, ct)
            ?? throw new NotFoundException("Cart item", productId);

        _cart.Remove(item);
        await _uow.SaveChangesAsync(ct);

        return await GetAsync(customerId, ct);
    }
}
