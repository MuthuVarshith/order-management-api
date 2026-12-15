using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OrderManagement.Application.DTOs;
using OrderManagement.Application.Interfaces;
using OrderManagement.Application.Services;
using OrderManagement.Domain.Entities;
using OrderManagement.Domain.Enums;
using OrderManagement.Domain.Exceptions;

namespace OrderManagement.UnitTests;

/// <summary>
/// Checkout rules in isolation. The repositories and the unit of work are mocked, so these
/// tests prove the business logic rather than the database.
/// </summary>
public class OrderServiceTests
{
    private readonly Mock<IOrderRepository> _orders = new();
    private readonly Mock<ICartRepository> _cart = new();
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICustomerRepository> _customers = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly OrderService _sut;

    public OrderServiceTests()
    {
        _uow.Setup(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<IAsyncDisposable>());

        _sut = new OrderService(_orders.Object, _cart.Object, _products.Object, _customers.Object,
                                _uow.Object, NullLogger<OrderService>.Instance);
    }

    private static Customer Customer(int id = 1) => new()
    {
        Id = id, FullName = "Asha Rao", Email = "asha@example.com", ShippingAddress = "12 MG Road, Bengaluru"
    };

    private static Product Product(int id = 1, int stock = 10, decimal price = 499.00m, bool active = true) => new()
    {
        Id = id, Sku = $"SKU-{id}", Name = $"Product {id}", Price = price, StockQuantity = stock, IsActive = active
    };

    private void GivenCart(params CartItem[] items)
        => _cart.Setup(c => c.GetForCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(items);

    // ---------- positive ----------

    [Fact]
    public async Task PlaceOrder_WithStockAvailable_CreatesOrderAndDecrementsStock()
    {
        var product = Product(stock: 10);
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Customer());
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        GivenCart(new CartItem { CustomerId = 1, ProductId = 1, Quantity = 3 });

        var result = await _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 1 });

        product.StockQuantity.Should().Be(7);
        result.Status.Should().Be(nameof(OrderStatus.Pending));
        result.TotalAmount.Should().Be(1497.00m);
        result.OrderNumber.Should().StartWith("ORD-");
        _uow.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PlaceOrder_CopiesThePriceAtPurchaseTime()
    {
        // A later price change must not rewrite what the customer actually paid.
        var product = Product(price: 250.00m, stock: 5);
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Customer());
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        GivenCart(new CartItem { CustomerId = 1, ProductId = 1, Quantity = 2 });

        var result = await _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 1 });
        product.Price = 999.00m;

        result.Items.Single().UnitPrice.Should().Be(250.00m);
    }

    [Fact]
    public async Task PlaceOrder_ClearsTheCart()
    {
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Customer());
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Product());
        GivenCart(new CartItem { CustomerId = 1, ProductId = 1, Quantity = 1 });

        await _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 1 });

        _cart.Verify(c => c.RemoveRange(It.IsAny<IEnumerable<CartItem>>()), Times.Once);
    }

    // ---------- negative ----------

    [Fact]
    public async Task PlaceOrder_WithEmptyCart_IsRejected()
    {
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Customer());
        GivenCart();

        var act = () => _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 1 });

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*empty cart*");
    }

    [Fact]
    public async Task PlaceOrder_ForUnknownCustomer_ThrowsNotFound()
    {
        _customers.Setup(c => c.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync((Customer?)null);

        var act = () => _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 404 });

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task PlaceOrder_WithoutShippingAddress_IsRejected()
    {
        var customer = Customer();
        customer.ShippingAddress = null;
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(customer);
        GivenCart(new CartItem { CustomerId = 1, ProductId = 1, Quantity = 1 });

        var act = () => _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 1 });

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*shipping address*");
    }

    [Fact]
    public async Task PlaceOrder_WithInactiveProduct_IsRejected()
    {
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Customer());
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Product(active: false));
        GivenCart(new CartItem { CustomerId = 1, ProductId = 1, Quantity = 1 });

        var act = () => _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 1 });

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*no longer available*");
    }

    [Fact]
    public async Task PlaceOrder_RollsBackWhenAnyLineFails()
    {
        // Two lines, the second short of stock: nothing may be committed.
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Customer());
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Product(1, stock: 10));
        _products.Setup(p => p.GetByIdAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(Product(2, stock: 1));
        GivenCart(
            new CartItem { CustomerId = 1, ProductId = 1, Quantity = 2 },
            new CartItem { CustomerId = 1, ProductId = 2, Quantity = 5 });

        var act = () => _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 1 });

        await act.Should().ThrowAsync<InsufficientStockException>();
        _uow.Verify(u => u.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
        _uow.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- boundary values on stock ----------

    [Theory]
    [InlineData(5, 5, true)]    // exactly the stock on hand: allowed
    [InlineData(5, 6, false)]   // one more than stock: rejected
    [InlineData(5, 1, true)]    // minimum order
    [InlineData(0, 1, false)]   // nothing in stock
    public async Task PlaceOrder_StockBoundaries(int stock, int requested, bool shouldSucceed)
    {
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Customer());
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Product(stock: stock));
        GivenCart(new CartItem { CustomerId = 1, ProductId = 1, Quantity = requested });

        var act = () => _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 1 });

        if (shouldSucceed)
            await act.Should().NotThrowAsync();
        else
            await act.Should().ThrowAsync<InsufficientStockException>();
    }

    [Fact]
    public async Task PlaceOrder_WhenStockIsExactlyConsumed_LeavesZeroNotNegative()
    {
        var product = Product(stock: 4);
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(Customer());
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(product);
        GivenCart(new CartItem { CustomerId = 1, ProductId = 1, Quantity = 4 });

        await _sut.PlaceOrderAsync(new PlaceOrderRequest { CustomerId = 1 });

        product.StockQuantity.Should().Be(0);
        product.StockQuantity.Should().BeGreaterThanOrEqualTo(0);
    }

    // ---------- status lifecycle ----------

    [Theory]
    [InlineData(OrderStatus.Pending, OrderStatus.Paid)]
    [InlineData(OrderStatus.Pending, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Paid, OrderStatus.Shipped)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Delivered)]
    public async Task UpdateStatus_AllowedTransitions_Succeed(OrderStatus from, OrderStatus to)
    {
        var order = new Order { Id = 1, OrderNumber = "ORD-1", Status = from, CustomerId = 1 };
        _orders.Setup(o => o.GetWithItemsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(order);

        var result = await _sut.UpdateStatusAsync(1, new UpdateOrderStatusRequest { Status = to });

        result.Status.Should().Be(to.ToString());
    }

    [Theory]
    [InlineData(OrderStatus.Delivered, OrderStatus.Pending)]
    [InlineData(OrderStatus.Shipped, OrderStatus.Cancelled)]
    [InlineData(OrderStatus.Cancelled, OrderStatus.Paid)]
    [InlineData(OrderStatus.Pending, OrderStatus.Delivered)]
    public async Task UpdateStatus_IllegalTransitions_AreRejected(OrderStatus from, OrderStatus to)
    {
        var order = new Order { Id = 1, OrderNumber = "ORD-1", Status = from, CustomerId = 1 };
        _orders.Setup(o => o.GetWithItemsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(order);

        var act = () => _sut.UpdateStatusAsync(1, new UpdateOrderStatusRequest { Status = to });

        await act.Should().ThrowAsync<InvalidOrderStateException>();
        order.Status.Should().Be(from);
    }

    [Fact]
    public async Task UpdateStatus_ToCancelled_ReturnsStockToInventory()
    {
        var product = Product(stock: 2);
        var order = new Order
        {
            Id = 1, OrderNumber = "ORD-1", Status = OrderStatus.Pending, CustomerId = 1,
            Items = new List<OrderItem> { new() { ProductId = 1, ProductName = "Product 1", Quantity = 3, UnitPrice = 499m } }
        };
        _orders.Setup(o => o.GetWithItemsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(product);

        await _sut.UpdateStatusAsync(1, new UpdateOrderStatusRequest { Status = OrderStatus.Cancelled });

        product.StockQuantity.Should().Be(5);
    }

    [Fact]
    public async Task UpdateStatus_ToTheSameStatus_IsANoOp()
    {
        var order = new Order { Id = 1, OrderNumber = "ORD-1", Status = OrderStatus.Paid, CustomerId = 1 };
        _orders.Setup(o => o.GetWithItemsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(order);

        var result = await _sut.UpdateStatusAsync(1, new UpdateOrderStatusRequest { Status = OrderStatus.Paid });

        result.Status.Should().Be(nameof(OrderStatus.Paid));
        _uow.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetById_WhenMissing_ThrowsNotFound()
    {
        _orders.Setup(o => o.GetWithItemsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync((Order?)null);

        await FluentActions.Awaiting(() => _sut.GetByIdAsync(99)).Should().ThrowAsync<NotFoundException>();
    }
}
