using Microsoft.Extensions.Logging;
using OrderManagement.Application.DTOs;
using OrderManagement.Application.Interfaces;
using OrderManagement.Domain.Entities;
using OrderManagement.Domain.Enums;
using OrderManagement.Domain.Exceptions;

namespace OrderManagement.Application.Services;

public class OrderService : IOrderService
{
    private readonly IOrderRepository _orders;
    private readonly ICartRepository _cart;
    private readonly IProductRepository _products;
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        IOrderRepository orders,
        ICartRepository cart,
        IProductRepository products,
        ICustomerRepository customers,
        IUnitOfWork uow,
        ILogger<OrderService> logger)
    {
        _orders = orders;
        _cart = cart;
        _products = products;
        _customers = customers;
        _uow = uow;
        _logger = logger;
    }

    /// <summary>
    /// Turns a cart into an order inside one database transaction: re-check stock, decrement it,
    /// write the order and its lines, then clear the cart. If any step fails the whole thing is
    /// rolled back, so stock is never consumed by an order that does not exist.
    /// </summary>
    public async Task<OrderResponse> PlaceOrderAsync(PlaceOrderRequest request, CancellationToken ct = default)
    {
        var customer = await _customers.GetByIdAsync(request.CustomerId, ct)
            ?? throw new NotFoundException("Customer", request.CustomerId);

        var cartItems = await _cart.GetForCustomerAsync(customer.Id, ct);

        if (cartItems.Count == 0)
            throw new BusinessRuleException("Cannot place an order with an empty cart.");

        var shippingAddress = request.ShippingAddress?.Trim() ?? customer.ShippingAddress;

        if (string.IsNullOrWhiteSpace(shippingAddress))
            throw new BusinessRuleException("A shipping address is required to place an order.");

        await using var transaction = await _uow.BeginTransactionAsync(ct);

        try
        {
            var order = new Order
            {
                OrderNumber = GenerateOrderNumber(),
                CustomerId = customer.Id,
                Customer = customer,
                Status = OrderStatus.Pending,
                PlacedAtUtc = DateTime.UtcNow,
                ShippingAddress = shippingAddress
            };

            foreach (var cartItem in cartItems)
            {
                // Reload inside the transaction: the cart may have been filled minutes ago.
                var product = await _products.GetByIdAsync(cartItem.ProductId, ct)
                    ?? throw new NotFoundException("Product", cartItem.ProductId);

                if (!product.IsActive)
                    throw new BusinessRuleException($"Product '{product.Name}' is no longer available.");

                if (cartItem.Quantity > product.StockQuantity)
                    throw new InsufficientStockException(product.Name, cartItem.Quantity, product.StockQuantity);

                product.StockQuantity -= cartItem.Quantity;
                product.UpdatedAtUtc = DateTime.UtcNow;
                _products.Update(product);

                order.Items.Add(new OrderItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Quantity = cartItem.Quantity,
                    UnitPrice = product.Price
                });
            }

            await _orders.AddAsync(order, ct);
            _cart.RemoveRange(cartItems);

            await _uow.SaveChangesAsync(ct);
            await _uow.CommitAsync(ct);

            _logger.LogInformation("Order {OrderNumber} placed for customer {CustomerId}, total {Total}",
                order.OrderNumber, customer.Id, order.TotalAmount);

            return order.ToResponse();
        }
        catch
        {
            await _uow.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<OrderResponse> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var order = await _orders.GetWithItemsAsync(id, ct) ?? throw new NotFoundException("Order", id);
        return order.ToResponse();
    }

    public async Task<IReadOnlyList<OrderResponse>> GetHistoryAsync(int customerId, CancellationToken ct = default)
    {
        _ = await _customers.GetByIdAsync(customerId, ct) ?? throw new NotFoundException("Customer", customerId);

        var orders = await _orders.GetHistoryAsync(customerId, ct);
        return orders.Select(o => o.ToResponse()).ToList();
    }

    /// <summary>
    /// Moves an order along its lifecycle. Cancelling returns the reserved stock; every other
    /// move is checked against the transition map so the status cannot go backwards.
    /// </summary>
    public async Task<OrderResponse> UpdateStatusAsync(int id, UpdateOrderStatusRequest request, CancellationToken ct = default)
    {
        var order = await _orders.GetWithItemsAsync(id, ct) ?? throw new NotFoundException("Order", id);

        if (order.Status == request.Status)
            return order.ToResponse();

        if (!order.CanTransitionTo(request.Status))
            throw new InvalidOrderStateException(order.OrderNumber, order.Status.ToString(), request.Status.ToString());

        await using var transaction = await _uow.BeginTransactionAsync(ct);

        try
        {
            if (request.Status == OrderStatus.Cancelled)
            {
                foreach (var item in order.Items)
                {
                    var product = await _products.GetByIdAsync(item.ProductId, ct);
                    if (product is null) continue;

                    product.StockQuantity += item.Quantity;
                    product.UpdatedAtUtc = DateTime.UtcNow;
                    _products.Update(product);
                }

                _logger.LogInformation("Order {OrderNumber} cancelled; stock returned", order.OrderNumber);
            }

            order.Status = request.Status;
            order.UpdatedAtUtc = DateTime.UtcNow;
            _orders.Update(order);

            await _uow.SaveChangesAsync(ct);
            await _uow.CommitAsync(ct);

            return order.ToResponse();
        }
        catch
        {
            await _uow.RollbackAsync(ct);
            throw;
        }
    }

    private static string GenerateOrderNumber()
        => $"ORD-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
}
