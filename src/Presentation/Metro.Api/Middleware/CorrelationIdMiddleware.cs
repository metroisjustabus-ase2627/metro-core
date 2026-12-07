namespace Metro.Api.Middleware;

/// <summary>
/// Reads <c>X-Correlation-Id</c> from the request or creates a new one, stores it in
/// <see cref="HttpContext.Items"/>, returns it in the response header and opens a logging
/// scope so every log line of the request carries <c>CorrelationId</c> (NFR-OBS-02).
/// </summary>
public sealed class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "CorrelationId";

    private const int MaxLength = 128;

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = IsValid(context.Request.Headers[HeaderName].ToString(), out var incoming)
            ? incoming
            : Guid.NewGuid().ToString("N");

        context.Items[ItemKey] = correlationId;

        // OnStarting keeps the header even when UseExceptionHandler clears the response on a 500.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (_logger.BeginScope("CorrelationId:{CorrelationId}", correlationId))
        {
            await _next(context);
        }
    }

    public static string? Get(HttpContext context) => context.Items[ItemKey] as string;

    // A client-supplied id is echoed in headers and logs: accept only short, plain tokens.
    private static bool IsValid(string value, out string correlationId)
    {
        correlationId = value.Trim();
        return correlationId.Length is > 0 and <= MaxLength
            && correlationId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':');
    }
}
