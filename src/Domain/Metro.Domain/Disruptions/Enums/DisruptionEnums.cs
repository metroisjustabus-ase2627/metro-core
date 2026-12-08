namespace Metro.Domain.Disruptions.Enums
{
    public enum DisruptionType
    {
        Delay = 1,
        Cancellation = 2,
        Diversion = 3,
        Other = 4
    }

    public enum DisruptionScope
    {
        Line = 1,
        Stop = 2,
        Trip = 3,
        PeriodOnLine = 4
    }

    public enum DisruptionStatus
    {
        Active = 1,
        Closed = 2
    }
}
