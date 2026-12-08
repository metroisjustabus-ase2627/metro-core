namespace Metro.Infrastructure.RabbitMQ
{
    public sealed class RabbitMqOptions
    {
        public const string SectionName = "RabbitMQ";

        public bool Enabled { get; set; } = true;
        public string HostName { get; set; } = string.Empty;
        public int Port { get; set; } = 5672;
        public string UserName { get; set; } = "guest";
        public string Password { get; set; } = "guest";
        public string VirtualHost { get; set; } = "/";
        public string ExchangeName { get; set; } = "metro.events";
        public int PollIntervalSeconds { get; set; } = 2;
        public int BatchSize { get; set; } = 25;
    }
}
