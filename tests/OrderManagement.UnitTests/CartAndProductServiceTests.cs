using FluentAssertions;
using Moq;
using OrderManagement.Application.DTOs;
using OrderManagement.Application.Interfaces;
using OrderManagement.Application.Services;
using OrderManagement.Domain.Entities;
using OrderManagement.Domain.Exceptions;

namespace OrderManagement.UnitTests;

public class CartServiceTests
{
    private readonly Mock<ICartRepository> _cart = new();
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<ICustomerRepository> _customers = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly CartService _sut;

    public CartServiceTests()
    {
        _customers.Setup(c => c.GetByIdAsync(1, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Customer { Id = 1, FullName = "Asha", Email = "a@b.com" });
        _cart.Setup(c => c.GetForCustomerAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync(Array.Empty<CartItem>());

        _sut = new CartService(_cart.Object, _products.Object, _customers.Object, _uow.Object);
    }

    [Fact]
    public async Task Add_WithEnoughStock_AddsTheItem()
    {
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new Product { Id = 1, Name = "Keyboard", Price = 1999m, StockQuantity = 5 });

        await _sut.AddAsync(1, new AddToCartRequest { ProductId = 1, Quantity = 2 });

        _cart.Verify(c => c.AddAsync(It.IsAny<CartItem>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Add_BeyondStock_IsRejected()
    {
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new Product { Id = 1, Name = "Keyboard", Price = 1999m, StockQuantity = 2 });

        var act = () => _sut.AddAsync(1, new AddToCartRequest { ProductId = 1, Quantity = 3 });

        await act.Should().ThrowAsync<InsufficientStockException>();
    }

    [Fact]
    public async Task Add_WhenItemAlreadyInCart_MergesQuantitiesAndRechecksStock()
    {
        // 2 already in the cart plus 2 more exceeds the 3 in stock, even though 2 alone would not.
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new Product { Id = 1, Name = "Keyboard", Price = 1999m, StockQuantity = 3 });
        _cart.Setup(c => c.FindAsync(1, 1, It.IsAny<CancellationToken>()))
             .ReturnsAsync(new CartItem { Id = 7, CustomerId = 1, ProductId = 1, Quantity = 2 });

        var act = () => _sut.AddAsync(1, new AddToCartRequest { ProductId = 1, Quantity = 2 });

        await act.Should().ThrowAsync<InsufficientStockException>()
                 .Where(e => e.Requested == 4 && e.Available == 3);
    }

    [Fact]
    public async Task Add_InactiveProduct_IsRejected()
    {
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>()))
                 .ReturnsAsync(new Product { Id = 1, Name = "Old Model", StockQuantity = 10, IsActive = false });

        var act = () => _sut.AddAsync(1, new AddToCartRequest { ProductId = 1, Quantity = 1 });

        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*not available*");
    }

    [Fact]
    public async Task Remove_WhenItemNotInCart_ThrowsNotFound()
    {
        _cart.Setup(c => c.FindAsync(1, 9, It.IsAny<CancellationToken>())).ReturnsAsync((CartItem?)null);

        await FluentActions.Awaiting(() => _sut.RemoveAsync(1, 9)).Should().ThrowAsync<NotFoundException>();
    }
}

public class ProductServiceTests
{
    private readonly Mock<IProductRepository> _products = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly ProductService _sut;

    public ProductServiceTests() => _sut = new ProductService(_products.Object, _uow.Object);

    [Fact]
    public async Task Create_UpperCasesTheSku()
    {
        Product? captured = null;
        _products.Setup(p => p.SkuExistsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _products.Setup(p => p.AddAsync(It.IsAny<Product>(), It.IsAny<CancellationToken>()))
                 .Callback<Product, CancellationToken>((p, _) => captured = p);

        await _sut.CreateAsync(new CreateProductRequest { Sku = "kb-01", Name = "Keyboard", Price = 1999m, StockQuantity = 5 });

        captured!.Sku.Should().Be("KB-01");
    }

    [Fact]
    public async Task Create_WithDuplicateSku_ThrowsConflict()
    {
        _products.Setup(p => p.SkuExistsAsync("KB-01", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var act = () => _sut.CreateAsync(new CreateProductRequest { Sku = "KB-01", Name = "Keyboard", Price = 1m, StockQuantity = 1 });

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task UpdateStock_SetsTheNewQuantity()
    {
        var product = new Product { Id = 1, Sku = "KB-01", Name = "Keyboard", StockQuantity = 5 };
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(product);

        var result = await _sut.UpdateStockAsync(1, new UpdateStockRequest { StockQuantity = 42 });

        result.StockQuantity.Should().Be(42);
        result.InStock.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateStock_ToZero_ReportsOutOfStock()
    {
        var product = new Product { Id = 1, Sku = "KB-01", Name = "Keyboard", StockQuantity = 5 };
        _products.Setup(p => p.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(product);

        var result = await _sut.UpdateStockAsync(1, new UpdateStockRequest { StockQuantity = 0 });

        result.InStock.Should().BeFalse();
    }
}
