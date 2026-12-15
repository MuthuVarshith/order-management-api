using OrderManagement.Application.DTOs;
using OrderManagement.Domain.Entities;

namespace OrderManagement.Application.Interfaces;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Product>> ListAsync(bool activeOnly, CancellationToken ct = default);
    Task<bool> SkuExistsAsync(string sku, CancellationToken ct = default);
    Task AddAsync(Product product, CancellationToken ct = default);
    void Update(Product product);
}

public interface ICustomerRepository
{
    Task<Customer?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<Customer?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task AddAsync(Customer customer, CancellationToken ct = default);
}

public interface ICartRepository
{
    Task<IReadOnlyList<CartItem>> GetForCustomerAsync(int customerId, CancellationToken ct = default);
    Task<CartItem?> FindAsync(int customerId, int productId, CancellationToken ct = default);
    Task AddAsync(CartItem item, CancellationToken ct = default);
    void Update(CartItem item);
    void Remove(CartItem item);
    void RemoveRange(IEnumerable<CartItem> items);
}

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<Order?> GetWithItemsAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<Order>> GetHistoryAsync(int customerId, CancellationToken ct = default);
    Task AddAsync(Order order, CancellationToken ct = default);
    void Update(Order order);
}

/// <summary>
/// Adds an explicit transaction to the usual unit of work: placing an order writes several
/// tables and must not leave stock decremented without the order that consumed it.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task<IAsyncDisposable> BeginTransactionAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}

public interface IProductService
{
    Task<ProductResponse> CreateAsync(CreateProductRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ProductResponse>> ListAsync(bool activeOnly, CancellationToken ct = default);
    Task<ProductResponse> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ProductResponse> UpdateStockAsync(int id, UpdateStockRequest request, CancellationToken ct = default);
}

public interface ICustomerService
{
    Task<CustomerResponse> CreateAsync(CreateCustomerRequest request, CancellationToken ct = default);
    Task<CustomerResponse> GetByIdAsync(int id, CancellationToken ct = default);
}

public interface ICartService
{
    Task<CartResponse> AddAsync(int customerId, AddToCartRequest request, CancellationToken ct = default);
    Task<CartResponse> GetAsync(int customerId, CancellationToken ct = default);
    Task<CartResponse> RemoveAsync(int customerId, int productId, CancellationToken ct = default);
}

public interface IOrderService
{
    Task<OrderResponse> PlaceOrderAsync(PlaceOrderRequest request, CancellationToken ct = default);
    Task<OrderResponse> GetByIdAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<OrderResponse>> GetHistoryAsync(int customerId, CancellationToken ct = default);
    Task<OrderResponse> UpdateStatusAsync(int id, UpdateOrderStatusRequest request, CancellationToken ct = default);
}
