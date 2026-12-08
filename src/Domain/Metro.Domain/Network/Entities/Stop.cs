using Metro.Shared.Entities;

namespace Metro.Domain.Network.Entities
{
    public class Stop : Entity
    {
        public string Code { get; private set; } = string.Empty;
        public string Name { get; private set; } = string.Empty;
        public bool IsActive { get; private set; } = true;

        private Stop()
        {
        }

        public Stop(string code, string name, bool isActive = true)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                throw new ArgumentException("Stop code is required.", nameof(code));
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Stop name is required.", nameof(name));
            }

            Code = code.Trim().ToUpperInvariant();
            Name = name.Trim();
            IsActive = isActive;
        }

        public void Update(string code, string name, bool? isActive = null)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                throw new ArgumentException("Stop code is required.", nameof(code));
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Stop name is required.", nameof(name));
            }

            Code = code.Trim().ToUpperInvariant();
            Name = name.Trim();
            if (isActive.HasValue)
            {
                IsActive = isActive.Value;
            }
        }

        public void Deactivate() => IsActive = false;
    }
}
