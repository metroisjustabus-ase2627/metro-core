namespace Metro.Domain.Messaging
{
    public interface ICorrelationContext
    {
        string CorrelationId { get; }
    }
}
