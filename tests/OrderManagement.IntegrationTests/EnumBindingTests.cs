using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using OrderManagement.Application.DTOs;
using OrderManagement.Domain.Enums;

namespace OrderManagement.IntegrationTests;

/// <summary>
/// Regression tests for DEF-002: a client posting { "status": "Delivered" } received 400,
/// because System.Text.Json binds enums as integers unless a string converter is registered.
/// The earlier tests missed it by serialising the enum themselves, which produced a number.
/// These tests send raw JSON, exactly as curl, Postman or a JavaScript client would.
/// </summary>
public class EnumBindingTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    public EnumBindingTests(ApiFactory factory) => _client = factory.CreateClient();

    private static StringContent Json(string raw) => new(raw, Encoding.UTF8, "application/json");

    private async Task<OrderResponse> PlaceOrderAsync()
    {
        var product = await (await _client.PostAsJsonAsync("/api/products", new CreateProductRequest
        {
            Sku = $"SKU-{Guid.NewGuid():N}"[..20].ToUpperInvariant(),
            Name = "Keyboard", Price = 500m, StockQuantity = 10
        })).Content.ReadFromJsonAsync<ProductResponse>();

        var customer = await (await _client.PostAsJsonAsync("/api/customers", new CreateCustomerRequest
        {
            FullName = "Asha Rao",
            Email = $"asha.{Guid.NewGuid():N}@example.com",
            ShippingAddress = "12 MG Road, Bengaluru"
        })).Content.ReadFromJsonAsync<CustomerResponse>();

        await _client.PostAsJsonAsync($"/api/customers/{customer!.Id}/cart",
            new AddToCartRequest { ProductId = product!.Id, Quantity = 1 });

        return (await (await _client.PostAsJsonAsync("/api/orders", new PlaceOrderRequest { CustomerId = customer.Id }))
            .Content.ReadFromJsonAsync<OrderResponse>())!;
    }

    [Fact]
    public async Task UpdateStatus_WithEnumAsString_IsAccepted()
    {
        var order = await PlaceOrderAsync();

        var response = await _client.PutAsync($"/api/orders/{order.Id}/status", Json("""{"status":"Paid"}"""));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<OrderResponse>();
        updated!.Status.Should().Be(nameof(OrderStatus.Paid));
    }

    [Fact]
    public async Task UpdateStatus_WithIllegalTransitionAsString_Returns409NotADeserialisationError()
    {
        var order = await PlaceOrderAsync();

        var response = await _client.PutAsync($"/api/orders/{order.Id}/status", Json("""{"status":"Delivered"}"""));

        // 409 proves the value bound and the state machine rejected it; 400 would mean the
        // request never reached the business rule at all.
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task UpdateStatus_WithUnknownEnumName_Returns400()
    {
        var order = await PlaceOrderAsync();

        var response = await _client.PutAsync($"/api/orders/{order.Id}/status", Json("""{"status":"Teleported"}"""));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task StatusIsSerialisedAsAName_NotANumber()
    {
        var order = await PlaceOrderAsync();

        var raw = await _client.GetStringAsync($"/api/orders/{order.Id}");

        using var document = JsonDocument.Parse(raw);
        document.RootElement.GetProperty("status").GetString().Should().Be(nameof(OrderStatus.Pending));
    }
}
