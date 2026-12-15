using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using OrderManagement.Application.DTOs;
using OrderManagement.Domain.Enums;

namespace OrderManagement.IntegrationTests;

/// <summary>
/// Full checkout journeys through the real HTTP pipeline: product and customer creation,
/// cart handling, transactional checkout, inventory movement and the order lifecycle.
/// </summary>
public class OrderFlowTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public OrderFlowTests(ApiFactory factory) => _client = factory.CreateClient();

    private async Task<ProductResponse> CreateProductAsync(int stock = 10, decimal price = 499.00m)
    {
        var response = await _client.PostAsJsonAsync("/api/products", new CreateProductRequest
        {
            Sku = $"SKU-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            Name = "Mechanical Keyboard",
            Price = price,
            StockQuantity = stock
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<ProductResponse>())!;
    }

    private async Task<CustomerResponse> CreateCustomerAsync(string? address = "12 MG Road, Bengaluru")
    {
        var response = await _client.PostAsJsonAsync("/api/customers", new CreateCustomerRequest
        {
            FullName = "Asha Rao",
            Email = $"asha.{Guid.NewGuid():N}@example.com",
            ShippingAddress = address
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CustomerResponse>())!;
    }

    // ---------- happy path ----------

    [Fact]
    public async Task FullCheckout_DecrementsStockAndEmptiesTheCart()
    {
        var product = await CreateProductAsync(stock: 10, price: 500m);
        var customer = await CreateCustomerAsync();

        await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart",
            new AddToCartRequest { ProductId = product.Id, Quantity = 3 });

        var orderResponse = await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id });
        orderResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var order = await orderResponse.Content.ReadFromJsonAsync<OrderResponse>();
        order!.TotalAmount.Should().Be(1500m);
        order.Status.Should().Be(nameof(OrderStatus.Pending));

        var updatedProduct = await _client.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}");
        updatedProduct!.StockQuantity.Should().Be(7);

        var cart = await _client.GetFromJsonAsync<CartResponse>($"/api/customers/{customer.Id}/cart");
        cart!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task OrderHistory_ReturnsPlacedOrdersNewestFirst()
    {
        var product = await CreateProductAsync(stock: 20);
        var customer = await CreateCustomerAsync();

        for (var i = 0; i < 2; i++)
        {
            await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart",
                new AddToCartRequest { ProductId = product.Id, Quantity = 1 });
            await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id });
        }

        var history = (await _client.GetFromJsonAsync<List<OrderResponse>>($"/api/customers/{customer.Id}/orders"))!;

        history.Should().HaveCount(2);
        history[0].PlacedAtUtc.Should().BeOnOrAfter(history[1].PlacedAtUtc);
    }

    // ---------- inventory protection ----------

    [Fact]
    public async Task AddToCart_BeyondStock_Returns409()
    {
        var product = await CreateProductAsync(stock: 2);
        var customer = await CreateCustomerAsync();

        var response = await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart",
            new AddToCartRequest { ProductId = product.Id, Quantity = 3 });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Checkout_AfterStockDropsBelowCart_Returns409AndLeavesStockUntouched()
    {
        // The cart is filled while stock is sufficient, then stock is reduced underneath it.
        var product = await CreateProductAsync(stock: 5);
        var customer = await CreateCustomerAsync();

        await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart",
            new AddToCartRequest { ProductId = product.Id, Quantity = 5 });

        await _client.PutAsJsonAsync($"/api/products/{product.Id}/stock", new UpdateStockRequest { StockQuantity = 2 });

        var response = await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var after = await _client.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}");
        after!.StockQuantity.Should().Be(2, "a failed checkout must not consume stock");
    }

    [Fact]
    public async Task Checkout_WithOneUnavailableLine_RollsBackEveryLine()
    {
        var good = await CreateProductAsync(stock: 10);
        var scarce = await CreateProductAsync(stock: 5);
        var customer = await CreateCustomerAsync();

        await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart", new AddToCartRequest { ProductId = good.Id, Quantity = 2 });
        await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart", new AddToCartRequest { ProductId = scarce.Id, Quantity = 5 });

        await _client.PutAsJsonAsync($"/api/products/{scarce.Id}/stock", new UpdateStockRequest { StockQuantity = 1 });

        var response = await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id });
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // The transaction must leave the healthy line alone as well.
        var goodAfter = await _client.GetFromJsonAsync<ProductResponse>($"/api/products/{good.Id}");
        goodAfter!.StockQuantity.Should().Be(10);
    }

    [Fact]
    public async Task Checkout_OfExactlyAllStock_Succeeds()
    {
        var product = await CreateProductAsync(stock: 4);
        var customer = await CreateCustomerAsync();

        await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart",
            new AddToCartRequest { ProductId = product.Id, Quantity = 4 });

        var response = await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var after = await _client.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}");
        after!.StockQuantity.Should().Be(0);
        after.InStock.Should().BeFalse();
    }

    // ---------- validation ----------

    [Fact]
    public async Task PlaceOrder_WithEmptyCart_Returns400()
    {
        var customer = await CreateCustomerAsync();

        var response = await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PlaceOrder_WithoutShippingAddressAnywhere_Returns400()
    {
        var product = await CreateProductAsync();
        var customer = await CreateCustomerAsync(address: null);

        await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart",
            new AddToCartRequest { ProductId = product.Id, Quantity = 1 });

        var response = await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1001)]
    public async Task AddToCart_WithInvalidQuantity_Returns400(int quantity)
    {
        var product = await CreateProductAsync();
        var customer = await CreateCustomerAsync();

        var response = await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart",
            new AddToCartRequest { ProductId = product.Id, Quantity = quantity });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateProduct_WithZeroPrice_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/products", new CreateProductRequest
        {
            Sku = "ZERO-1", Name = "Free Item", Price = 0m, StockQuantity = 1
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateProduct_WithDuplicateSku_Returns409()
    {
        var product = await CreateProductAsync();

        var response = await _client.PostAsJsonAsync("/api/products", new CreateProductRequest
        {
            Sku = product.Sku, Name = "Clone", Price = 10m, StockQuantity = 1
        });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task CreateCustomer_WithDuplicateEmail_Returns409()
    {
        var customer = await CreateCustomerAsync();

        var response = await _client.PostAsJsonAsync("/api/customers", new CreateCustomerRequest
        {
            FullName = "Impostor", Email = customer.Email, ShippingAddress = "Somewhere"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GetProduct_ThatDoesNotExist_Returns404()
        => (await _client.GetAsync("/api/products/999999")).StatusCode.Should().Be(HttpStatusCode.NotFound);

    // ---------- order lifecycle ----------

    [Fact]
    public async Task OrderStatus_FollowsTheAllowedLifecycle()
    {
        var product = await CreateProductAsync(stock: 10);
        var customer = await CreateCustomerAsync();
        await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart", new AddToCartRequest { ProductId = product.Id, Quantity = 1 });
        var order = await (await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id }))
            .Content.ReadFromJsonAsync<OrderResponse>();

        foreach (var next in new[] { OrderStatus.Paid, OrderStatus.Shipped, OrderStatus.Delivered })
        {
            var response = await _client.PutAsJsonAsync($"/api/orders/{order!.Id}/status", new UpdateOrderStatusRequest { Status = next });
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        var final = await _client.GetFromJsonAsync<OrderResponse>($"/api/orders/{order!.Id}");
        final!.Status.Should().Be(nameof(OrderStatus.Delivered));
    }

    [Fact]
    public async Task OrderStatus_CannotSkipFromPendingToDelivered()
    {
        var product = await CreateProductAsync(stock: 10);
        var customer = await CreateCustomerAsync();
        await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart", new AddToCartRequest { ProductId = product.Id, Quantity = 1 });
        var order = await (await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id }))
            .Content.ReadFromJsonAsync<OrderResponse>();

        var response = await _client.PutAsJsonAsync($"/api/orders/{order!.Id}/status",
            new UpdateOrderStatusRequest { Status = OrderStatus.Delivered });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task CancellingAnOrder_ReturnsStockToInventory()
    {
        var product = await CreateProductAsync(stock: 10);
        var customer = await CreateCustomerAsync();
        await _client.PostAsJsonAsync($"/api/customers/{customer.Id}/cart", new AddToCartRequest { ProductId = product.Id, Quantity = 4 });
        var order = await (await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id }))
            .Content.ReadFromJsonAsync<OrderResponse>();

        (await _client.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}"))!.StockQuantity.Should().Be(6);

        await _client.PutAsJsonAsync($"/api/orders/{order!.Id}/status", new UpdateOrderStatusRequest { Status = OrderStatus.Cancelled });

        (await _client.GetFromJsonAsync<ProductResponse>($"/api/products/{product.Id}"))!.StockQuantity.Should().Be(10);
    }

    [Fact]
    public async Task Health_Returns200() => (await _client.GetAsync("/health")).StatusCode.Should().Be(HttpStatusCode.OK);
}

