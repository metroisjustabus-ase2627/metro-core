using Metro.Shared.Entities;

namespace Metro.Domain.Network.Entities
{
    public class Line : Entity
    {
        private readonly List<LineStop> _stops = [];

        public string Code { get; private set; } = string.Empty;
        public string Name { get; private set; } = string.Empty;
        public int DefaultCapacity { get; private set; }
        public bool IsActive { get; private set; } = true;
        public IReadOnlyCollection<LineStop> Stops => _stops.AsReadOnly();

        private Line()
        {
        }

        public Line(string code, string name, int defaultCapacity, IEnumerable<Guid> orderedStopIds, bool isActive = true)
        {
            ValidateFields(code, name, defaultCapacity);
            Code = code.Trim().ToUpperInvariant();
            Name = name.Trim();
            DefaultCapacity = defaultCapacity;
            IsActive = isActive;
            ReplaceStops(orderedStopIds);
        }

        public void Update(string code, string name, int defaultCapacity, IEnumerable<Guid> orderedStopIds, bool? isActive = null)
        {
            ValidateFields(code, name, defaultCapacity);
            Code = code.Trim().ToUpperInvariant();
            Name = name.Trim();
            DefaultCapacity = defaultCapacity;
            if (isActive.HasValue)
            {
                IsActive = isActive.Value;
            }

            ReplaceStops(orderedStopIds);
        }

        public void ReplaceStops(IEnumerable<Guid> orderedStopIds)
        {
            var stopList = orderedStopIds?.ToList() ?? [];
            if (stopList.Count < 2)
            {
                throw new ArgumentException("A line must have at least two stops.", nameof(orderedStopIds));
            }

            if (stopList.Distinct().Count() != stopList.Count)
            {
                throw new ArgumentException("A line cannot contain duplicate stops.", nameof(orderedStopIds));
            }

            _stops.Clear();
            for (var i = 0; i < stopList.Count; i++)
            {
                _stops.Add(new LineStop(Id, stopList[i], i + 1));
            }
        }

        public void Deactivate() => IsActive = false;

        private static void ValidateFields(string code, string name, int defaultCapacity)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                throw new ArgumentException("Line code is required.", nameof(code));
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Line name is required.", nameof(name));
            }

            if (defaultCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(defaultCapacity), "Default capacity must be greater than zero.");
            }
        }
    }
}
