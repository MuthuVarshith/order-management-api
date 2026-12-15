using OrderManagement.Application.DTOs;
using OrderManagement.Application.Interfaces;
using OrderManagement.Domain.Entities;
using OrderManagement.Domain.Exceptions;

namespace OrderManagement.Application.Services;

public class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _customers;
    private readonly IUnitOfWork _uow;

    public CustomerService(ICustomerRepository customers, IUnitOfWork uow)
    {
        _customers = customers;
        _uow = uow;
    }

    public async Task<CustomerResponse> CreateAsync(CreateCustomerRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _customers.GetByEmailAsync(email, ct) is not null)
            throw new ConflictException($"A customer with email '{email}' already exists.");

        var customer = new Customer
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PhoneNumber = request.PhoneNumber?.Trim(),
            ShippingAddress = request.ShippingAddress?.Trim()
        };

        await _customers.AddAsync(customer, ct);
        await _uow.SaveChangesAsync(ct);

        return customer.ToResponse();
    }

    public async Task<CustomerResponse> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var customer = await _customers.GetByIdAsync(id, ct) ?? throw new NotFoundException("Customer", id);
        return customer.ToResponse();
    }
}
