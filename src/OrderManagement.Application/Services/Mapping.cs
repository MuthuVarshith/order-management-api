using OrderManagement.Application.DTOs;
using OrderManagement.Domain.Entities;

namespace OrderManagement.Application.Services;

public static class Mapping
{
    public static ProductResponse ToResponse(this Product p) => new()
    {
        Id = p.Id, Sku = p.Sku, Name = p.Name, Description = p.Description,
        Price = p.Price, StockQuantity = p.StockQuantity, IsActive = p.IsActive
    };

    public static CustomerResponse ToResponse(this Customer c) => new()
    {
        Id = c.Id, FullName = c.FullName, Email = c.Email,
        PhoneNumber = c.PhoneNumber, ShippingAddress = c.ShippingAddress
    };

    public static OrderResponse ToResponse(this Order o) => new()
    {
        Id = o.Id,
        OrderNumber = o.OrderNumber,
        CustomerId = o.CustomerId,
        CustomerName = o.Customer?.FullName ?? string.Empty,
        Status = o.Status.ToString(),
        PlacedAtUtc = o.PlacedAtUtc,
        ShippingAddress = o.ShippingAddress,
        TotalAmount = o.TotalAmount,
        Items = o.Items.Select(i => new OrderItemResponse
        {
            ProductId = i.ProductId,
            ProductName = i.ProductName,
            Quantity = i.Quantity,
            UnitPrice = i.UnitPrice,
            LineTotal = i.LineTotal
        }).ToList()
    };
}
