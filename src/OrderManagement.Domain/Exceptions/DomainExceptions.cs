namespace OrderManagement.Domain.Exceptions;

public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message) { }
}

public class NotFoundException : DomainException
{
    public NotFoundException(string resource, object key)
        : base($"{resource} with identifier '{key}' was not found.") { }
}

public class ConflictException : DomainException
{
    public ConflictException(string message) : base(message) { }
}

public class BusinessRuleException : DomainException
{
    public BusinessRuleException(string message) : base(message) { }
}

/// <summary>Raised when an order asks for more units than remain in stock.</summary>
public class InsufficientStockException : DomainException
{
    public InsufficientStockException(string productName, int requested, int available)
        : base($"Insufficient stock for '{productName}': requested {requested}, available {available}.")
    {
        ProductName = productName;
        Requested = requested;
        Available = available;
    }

    public string ProductName { get; }
    public int Requested { get; }
    public int Available { get; }
}

/// <summary>Raised when a status change is not on the allowed transition map.</summary>
public class InvalidOrderStateException : DomainException
{
    public InvalidOrderStateException(string orderNumber, string from, string to)
        : base($"Order '{orderNumber}' cannot move from {from} to {to}.") { }
}
