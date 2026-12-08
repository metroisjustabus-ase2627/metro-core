using Metro.Domain.Messaging;

namespace Metro.Api.Middleware
{
    public sealed class HttpCorrelationContext : ICorrelationContext
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public HttpCorrelationContext(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public string CorrelationId
        {
            get
            {
                var context = _httpContextAccessor.HttpContext;
                if (context is not null)
                {
                    var fromMiddleware = CorrelationIdMiddleware.Get(context);
                    if (!string.IsNullOrWhiteSpace(fromMiddleware))
                    {
                        return fromMiddleware;
                    }

                    if (!string.IsNullOrWhiteSpace(context.TraceIdentifier))
                    {
                        return context.TraceIdentifier;
                    }
                }

                return Guid.NewGuid().ToString("N");
            }
        }
    }
}
