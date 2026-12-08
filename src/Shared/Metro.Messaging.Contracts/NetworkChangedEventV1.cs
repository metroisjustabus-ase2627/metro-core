namespace Metro.Messaging.Contracts
{
    public sealed record NetworkChangedEventV1
    {
        public Guid MessageId { get; init; }
        public string SchemaVersion { get; init; } = EventSchemaVersions.V1;
        public DateTime OccurredAtUtc { get; init; }
        public string CorrelationId { get; init; } = string.Empty;
        public string ChangeKind { get; init; } = string.Empty;
        public Guid? LineId { get; init; }
        public IReadOnlyList<Guid> StopIds { get; init; } = [];
        public IReadOnlyList<Guid> TripTemplateIds { get; init; } = [];
        public int AffectedHorizonDays { get; init; } = 7;
        public string Summary { get; init; } = string.Empty;
    }
}
