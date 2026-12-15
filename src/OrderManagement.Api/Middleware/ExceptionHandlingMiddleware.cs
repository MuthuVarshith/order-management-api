using System.Net;
using System.Text.Json;
using OrderManagement.Domain.Exceptions;

namespace OrderManagement.Api.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleAsync(context, ex);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception exception)
    {
        var (status, title) = exception switch
        {
            NotFoundException => (HttpStatusCode.NotFound, "Resource not found"),
            ConflictException => (HttpStatusCode.Conflict, "Conflict"),
            // 409 rather than 400: the request was valid, the stock level changed under it.
            InsufficientStockException => (HttpStatusCode.Conflict, "Insufficient stock"),
            InvalidOrderStateException => (HttpStatusCode.Conflict, "Invalid status transition"),
            BusinessRuleException => (HttpStatusCode.BadRequest, "Request rejected"),
            _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred")
        };

        if (status == HttpStatusCode.InternalServerError)
            _logger.LogError(exception, "Unhandled exception on {Path}", context.Request.Path);

        var problem = new
        {
            title,
            status = (int)status,
            detail = status == HttpStatusCode.InternalServerError
                ? "The request could not be completed. Quote the trace identifier to support."
                : exception.Message,
            traceId = context.TraceIdentifier,
            instance = context.Request.Path.Value
        };

        context.Response.Clear();
        context.Response.StatusCode = (int)status;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsync(JsonSerializer.Serialize(problem,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }
}
