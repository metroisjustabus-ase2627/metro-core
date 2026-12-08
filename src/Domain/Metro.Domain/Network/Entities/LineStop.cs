using Metro.Shared.Entities;

namespace Metro.Domain.Network.Entities
{
    public class LineStop : Entity
    {
        public Guid LineId { get; private set; }
        public Guid StopId { get; private set; }
        public int OrderIndex { get; private set; }

        private LineStop()
        {
        }

        public LineStop(Guid lineId, Guid stopId, int orderIndex)
        {
            if (orderIndex < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(orderIndex), "Stop order index must be >= 1.");
            }

            LineId = lineId;
            StopId = stopId;
            OrderIndex = orderIndex;
        }
    }
}
