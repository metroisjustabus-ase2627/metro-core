using Microsoft.Extensions.Primitives;

namespace Metro.Notifications.Middleware
{
    public sealed class CorrelationIdMiddleware
    {
        public const string HeaderName = "X-Correlation-Id";

        private readonly RequestDelegate _next;
        private readonly ILogger<CorrelationIdMiddleware> _logger;

        public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var correlationId = Resolve(context.Request.Headers);
            context.TraceIdentifier = correlationId;

            context.Response.OnStarting(() =>
            {
                context.Response.Headers[HeaderName] = correlationId;
                return Task.CompletedTask;
            });

            using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
            {
                await _next(context);
            }
        }

        private static string Resolve(IHeaderDictionary headers)
        {
            if (headers.TryGetValue(HeaderName, out StringValues values))
            {
                var candidate = values.FirstOrDefault()?.Trim();
                if (!string.IsNullOrWhiteSpace(candidate) && candidate.Length <= 128)
                {
                    return candidate;
                }
            }

            return Guid.NewGuid().ToString("N");
        }
    }
}
