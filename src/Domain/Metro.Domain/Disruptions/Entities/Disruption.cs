using Metro.Domain.Disruptions.Enums;
using Metro.Shared.Entities;

namespace Metro.Domain.Disruptions.Entities
{
    public class Disruption : Entity
    {
        private readonly List<DisruptionAffectedStop> _affectedStops = [];

        public DisruptionType Type { get; private set; }
        public DisruptionScope Scope { get; private set; }
        public Guid? TargetLineId { get; private set; }
        public Guid? TargetTripTemplateId { get; private set; }
        public DateOnly? TargetDate { get; private set; }
        public DateTime StartsAtUtc { get; private set; }
        public DateTime EndsAtUtc { get; private set; }
        public int? DelayMinutes { get; private set; }
        public string Description { get; private set; } = string.Empty;
        public DisruptionStatus Status { get; private set; } = DisruptionStatus.Active;
        public DateTime CreatedAtUtc { get; private set; }
        public DateTime? ClosedAtUtc { get; private set; }
        public IReadOnlyCollection<DisruptionAffectedStop> AffectedStops => _affectedStops.AsReadOnly();

        private Disruption()
        {
        }

        public Disruption(
            DisruptionType type,
            DisruptionScope scope,
            Guid? targetLineId,
            Guid? targetTripTemplateId,
            DateOnly? targetDate,
            DateTime startsAtUtc,
            DateTime endsAtUtc,
            int? delayMinutes,
            string description,
            IEnumerable<Guid>? affectedStopIds,
            DateTime createdAtUtc)
        {
            Validate(type, scope, targetLineId, targetTripTemplateId, targetDate, startsAtUtc, endsAtUtc, delayMinutes, description, affectedStopIds);

            Type = type;
            Scope = scope;
            TargetLineId = targetLineId;
            TargetTripTemplateId = targetTripTemplateId;
            TargetDate = targetDate;
            StartsAtUtc = startsAtUtc;
            EndsAtUtc = endsAtUtc;
            DelayMinutes = type == DisruptionType.Delay ? delayMinutes : null;
            Description = description.Trim();
            Status = DisruptionStatus.Active;
            CreatedAtUtc = createdAtUtc;

            ReplaceAffectedStops(affectedStopIds);
        }

        public void Update(
            DisruptionType type,
            DisruptionScope scope,
            Guid? targetLineId,
            Guid? targetTripTemplateId,
            DateOnly? targetDate,
            DateTime startsAtUtc,
            DateTime endsAtUtc,
            int? delayMinutes,
            string description,
            IEnumerable<Guid>? affectedStopIds)
        {
            if (Status == DisruptionStatus.Closed)
            {
                throw new InvalidOperationException("Cannot update a closed disruption.");
            }

            Validate(type, scope, targetLineId, targetTripTemplateId, targetDate, startsAtUtc, endsAtUtc, delayMinutes, description, affectedStopIds);

            Type = type;
            Scope = scope;
            TargetLineId = targetLineId;
            TargetTripTemplateId = targetTripTemplateId;
            TargetDate = targetDate;
            StartsAtUtc = startsAtUtc;
            EndsAtUtc = endsAtUtc;
            DelayMinutes = type == DisruptionType.Delay ? delayMinutes : null;
            Description = description.Trim();

            ReplaceAffectedStops(affectedStopIds);
        }

        public bool Close(DateTime closedAtUtc)
        {
            if (Status == DisruptionStatus.Closed)
            {
                return false;
            }

            Status = DisruptionStatus.Closed;
            ClosedAtUtc = closedAtUtc;
            return true;
        }

        private void ReplaceAffectedStops(IEnumerable<Guid>? affectedStopIds)
        {
            _affectedStops.Clear();
            if (affectedStopIds is null)
            {
                return;
            }

            foreach (var stopId in affectedStopIds.Distinct())
            {
                _affectedStops.Add(new DisruptionAffectedStop(Id, stopId));
            }
        }

        private static void Validate(
            DisruptionType type,
            DisruptionScope scope,
            Guid? targetLineId,
            Guid? targetTripTemplateId,
            DateOnly? targetDate,
            DateTime startsAtUtc,
            DateTime endsAtUtc,
            int? delayMinutes,
            string description,
            IEnumerable<Guid>? affectedStopIds)
        {
            if (endsAtUtc <= startsAtUtc)
            {
                throw new ArgumentException("Disruption end time must be after start time.", nameof(endsAtUtc));
            }

            if (string.IsNullOrWhiteSpace(description))
            {
                throw new ArgumentException("Disruption description is required.", nameof(description));
            }

            if (type == DisruptionType.Delay && (!delayMinutes.HasValue || delayMinutes.Value <= 0))
            {
                throw new ArgumentException("DelayMinutes must be greater than zero for Delay disruptions.", nameof(delayMinutes));
            }

            if (type != DisruptionType.Delay && delayMinutes.HasValue)
            {
                throw new ArgumentException("DelayMinutes must be null when disruption type is not Delay.", nameof(delayMinutes));
            }

            var stopList = affectedStopIds?.Distinct().ToList() ?? [];

            if ((scope == DisruptionScope.Line || scope == DisruptionScope.PeriodOnLine) && !targetLineId.HasValue)
            {
                throw new ArgumentException("TargetLineId is required for Line or PeriodOnLine scope.", nameof(targetLineId));
            }

            if (scope == DisruptionScope.Stop && stopList.Count == 0)
            {
                throw new ArgumentException("At least one affected stop is required for Stop scope.", nameof(affectedStopIds));
            }

            if (scope == DisruptionScope.Trip && (!targetTripTemplateId.HasValue || !targetDate.HasValue))
            {
                throw new ArgumentException("TargetTripTemplateId and TargetDate are required for Trip scope.", nameof(targetTripTemplateId));
            }

            if (type == DisruptionType.Diversion && stopList.Count == 0)
            {
                throw new ArgumentException("At least one skipped stop is required for Diversion disruptions.", nameof(affectedStopIds));
            }
        }
    }
}
