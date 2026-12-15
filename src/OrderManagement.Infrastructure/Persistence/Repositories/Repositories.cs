using Microsoft.EntityFrameworkCore;
using OrderManagement.Application.Interfaces;
using OrderManagement.Domain.Entities;

namespace OrderManagement.Infrastructure.Persistence.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly AppDbContext _context;
    public ProductRepository(AppDbContext context) => _context = context;

    public async Task<Product?> GetByIdAsync(int id, CancellationToken ct = default)
        => await _context.Products.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<IReadOnlyList<Product>> ListAsync(bool activeOnly, CancellationToken ct = default)
        => await _context.Products
            .Where(p => !activeOnly || p.IsActive)
            .OrderBy(p => p.Name)
            .AsNoTracking()
            .ToListAsync(ct);

    public async Task<bool> SkuExistsAsync(string sku, CancellationToken ct = default)
        => await _context.Products.AnyAsync(p => p.Sku == sku, ct);

    public async Task AddAsync(Product product, CancellationToken ct = default)
        => await _context.Products.AddAsync(product, ct);

    public void Update(Product product) => _context.Products.Update(product);
}

public class CustomerRepository : ICustomerRepository
{
    private readonly AppDbContext _context;
    public CustomerRepository(AppDbContext context) => _context = context;

    public async Task<Customer?> GetByIdAsync(int id, CancellationToken ct = default)
        => await _context.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Customer?> GetByEmailAsync(string email, CancellationToken ct = default)
        => await _context.Customers.FirstOrDefaultAsync(c => c.Email == email, ct);

    public async Task AddAsync(Customer customer, CancellationToken ct = default)
        => await _context.Customers.AddAsync(customer, ct);
}

public class CartRepository : ICartRepository
{
    private readonly AppDbContext _context;
    public CartRepository(AppDbContext context) => _context = context;

    public async Task<IReadOnlyList<CartItem>> GetForCustomerAsync(int customerId, CancellationToken ct = default)
        => await _context.CartItems
            .Include(c => c.Product)
            .Where(c => c.CustomerId == customerId)
            .ToListAsync(ct);

    public async Task<CartItem?> FindAsync(int customerId, int productId, CancellationToken ct = default)
        => await _context.CartItems
            .Include(c => c.Product)
            .FirstOrDefaultAsync(c => c.CustomerId == customerId && c.ProductId == productId, ct);

    public async Task AddAsync(CartItem item, CancellationToken ct = default)
        => await _context.CartItems.AddAsync(item, ct);

    public void Update(CartItem item) => _context.CartItems.Update(item);
    public void Remove(CartItem item) => _context.CartItems.Remove(item);
    public void RemoveRange(IEnumerable<CartItem> items) => _context.CartItems.RemoveRange(items);
}

public class OrderRepository : IOrderRepository
{
    private readonly AppDbContext _context;
    public OrderRepository(AppDbContext context) => _context = context;

    public async Task<Order?> GetByIdAsync(int id, CancellationToken ct = default)
        => await _context.Orders.FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<Order?> GetWithItemsAsync(int id, CancellationToken ct = default)
        => await _context.Orders
            .Include(o => o.Items)
            .Include(o => o.Customer)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<IReadOnlyList<Order>> GetHistoryAsync(int customerId, CancellationToken ct = default)
        => await _context.Orders
            .Include(o => o.Items)
            .Include(o => o.Customer)
            .Where(o => o.CustomerId == customerId)
            .OrderByDescending(o => o.PlacedAtUtc)
            .ToListAsync(ct);

    public async Task AddAsync(Order order, CancellationToken ct = default)
        => await _context.Orders.AddAsync(order, ct);

    public void Update(Order order) => _context.Orders.Update(order);
}
