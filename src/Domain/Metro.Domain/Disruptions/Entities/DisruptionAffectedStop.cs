using Metro.Shared.Entities;

namespace Metro.Domain.Disruptions.Entities
{
    public class DisruptionAffectedStop : Entity
    {
        public Guid DisruptionId { get; private set; }
        public Guid StopId { get; private set; }

        private DisruptionAffectedStop()
        {
        }

        public DisruptionAffectedStop(Guid disruptionId, Guid stopId)
        {
            DisruptionId = disruptionId;
            StopId = stopId;
        }
    }
}
