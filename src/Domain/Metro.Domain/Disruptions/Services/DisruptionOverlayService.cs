using Metro.Domain.Disruptions.Enums;

namespace Metro.Domain.Disruptions.Services
{
    public sealed record ActiveDisruptionSnapshot(
        Guid Id,
        DisruptionType Type,
        DisruptionScope Scope,
        Guid? TargetLineId,
        Guid? TargetTripTemplateId,
        DateOnly? TargetDate,
        DateTime StartsAtUtc,
        DateTime EndsAtUtc,
        int? DelayMinutes,
        string Description,
        IReadOnlyList<Guid> AffectedStopIds);

    public sealed record TripDisruptionOverlay(
        bool IsCancelled,
        int? EffectiveDelayMinutes,
        IReadOnlySet<Guid> SkippedStopIds,
        IReadOnlyList<ActiveDisruptionSnapshot> ActiveDisruptions);

    public static class DisruptionOverlayService
    {
        private static readonly TimeZoneInfo LisbonTimeZone = ResolveLisbonTimeZone();

        public static TripDisruptionOverlay ComputeOverlay(
            Guid lineId,
            Guid tripTemplateId,
            DateOnly tripDate,
            IReadOnlyList<(Guid StopId, TimeOnly ExpectedTime)> stopTimes,
            IReadOnlyList<ActiveDisruptionSnapshot> activeDisruptions)
        {
            if (activeDisruptions.Count == 0 || stopTimes.Count == 0)
            {
                return new TripDisruptionOverlay(false, null, new HashSet<Guid>(), []);
            }

            var tripStartUtc = ToUtc(tripDate, stopTimes[0].ExpectedTime);
            var tripEndUtc = ToUtc(tripDate, stopTimes[^1].ExpectedTime);
            var tripStopIdSet = stopTimes.Select(s => s.StopId).ToHashSet();

            var matching = new List<ActiveDisruptionSnapshot>();
            foreach (var d in activeDisruptions)
            {
                if (!Overlaps(d, tripTemplateId, tripDate, tripStartUtc, tripEndUtc))
                {
                    continue;
                }

                if (AffectsTrip(d, lineId, tripTemplateId, tripDate, tripStopIdSet))
                {
                    matching.Add(d);
                }
            }

            if (matching.Count == 0)
            {
                return new TripDisruptionOverlay(false, null, new HashSet<Guid>(), []);
            }

            var isCancelled = matching.Any(d => d.Type == DisruptionType.Cancellation);

            var skippedStops = new HashSet<Guid>();
            foreach (var d in matching.Where(x => x.Type == DisruptionType.Diversion))
            {
                foreach (var stopId in d.AffectedStopIds)
                {
                    if (tripStopIdSet.Contains(stopId))
                    {
                        skippedStops.Add(stopId);
                    }
                }
            }

            int? effectiveDelay = null;
            var delayDisruptions = matching
                .Where(d => d.Type == DisruptionType.Delay && d.DelayMinutes.HasValue && d.DelayMinutes.Value > 0)
                .ToList();

            if (delayDisruptions.Count > 0)
            {
                // DIS-D2: Trip > Stop > Line > PeriodOnLine; ties take largest delay.
                var bestRank = delayDisruptions.Max(d => ScopePrecedence(d.Scope));
                effectiveDelay = delayDisruptions
                    .Where(d => ScopePrecedence(d.Scope) == bestRank)
                    .Max(d => d.DelayMinutes!.Value);
            }

            return new TripDisruptionOverlay(isCancelled, effectiveDelay, skippedStops, matching);
        }

        public static TimeOnly ApplyDelay(TimeOnly expectedTime, int? delayMinutes)
        {
            if (!delayMinutes.HasValue || delayMinutes.Value <= 0)
            {
                return expectedTime;
            }

            return expectedTime.AddMinutes(delayMinutes.Value);
        }

        private static int ScopePrecedence(DisruptionScope scope) => scope switch
        {
            DisruptionScope.Trip => 4,
            DisruptionScope.Stop => 3,
            DisruptionScope.Line => 2,
            DisruptionScope.PeriodOnLine => 1,
            _ => 0
        };

        private static bool Overlaps(
            ActiveDisruptionSnapshot disruption,
            Guid tripTemplateId,
            DateOnly tripDate,
            DateTime tripStartUtc,
            DateTime tripEndUtc)
        {
            if (disruption.Scope == DisruptionScope.Trip)
            {
                return disruption.TargetTripTemplateId == tripTemplateId && disruption.TargetDate == tripDate;
            }

            return disruption.StartsAtUtc <= tripEndUtc && disruption.EndsAtUtc >= tripStartUtc;
        }

        private static bool AffectsTrip(
            ActiveDisruptionSnapshot disruption,
            Guid lineId,
            Guid tripTemplateId,
            DateOnly tripDate,
            HashSet<Guid> tripStopIds) => disruption.Scope switch
            {
                DisruptionScope.Trip => disruption.TargetTripTemplateId == tripTemplateId && disruption.TargetDate == tripDate,
                DisruptionScope.Stop => disruption.AffectedStopIds.Any(tripStopIds.Contains),
                DisruptionScope.Line => disruption.TargetLineId == lineId,
                DisruptionScope.PeriodOnLine => disruption.TargetLineId == lineId,
                _ => false
            };

        private static DateTime ToUtc(DateOnly date, TimeOnly time)
        {
            var unspecified = date.ToDateTime(time, DateTimeKind.Unspecified);
            if (LisbonTimeZone.IsInvalidTime(unspecified))
            {
                unspecified = unspecified.AddHours(1);
            }

            return TimeZoneInfo.ConvertTimeToUtc(unspecified, LisbonTimeZone);
        }

        private static TimeZoneInfo ResolveLisbonTimeZone()
        {
            foreach (var id in new[] { "Europe/Lisbon", "GMT Standard Time" })
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(id);
                }
                catch (TimeZoneNotFoundException)
                {
                }
                catch (InvalidTimeZoneException)
                {
                }
            }

            return TimeZoneInfo.Utc;
        }
    }
}
