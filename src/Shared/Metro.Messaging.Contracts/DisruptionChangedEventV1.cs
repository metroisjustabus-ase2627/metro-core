namespace Metro.Messaging.Contracts
{
    public sealed record DisruptionChangedEventV1
    {
        public Guid MessageId { get; init; }
        public string SchemaVersion { get; init; } = EventSchemaVersions.V1;
        public DateTime OccurredAtUtc { get; init; }
        public string CorrelationId { get; init; } = string.Empty;
        public Guid DisruptionId { get; init; }
        public string ChangeKind { get; init; } = string.Empty;
        public string DisruptionType { get; init; } = string.Empty;
        public string Scope { get; init; } = string.Empty;
        public Guid? LineId { get; init; }
        public IReadOnlyList<Guid> StopIds { get; init; } = [];
        public IReadOnlyList<Guid> TripTemplateIds { get; init; } = [];
        public DateTime StartsAtUtc { get; init; }
        public DateTime EndsAtUtc { get; init; }
        public int? DelayMinutes { get; init; }
        public int? DelayDeltaMinutes { get; init; }
        public string Summary { get; init; } = string.Empty;
    }
}
