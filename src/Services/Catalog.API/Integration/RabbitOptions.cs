namespace Catalog.API.Integration
{
    public class RabbitOptions
    {
        public string HostName { get; set; }
        public string UserName { get; set; }
        public string Password { get; set; }
        public int Port { get; set; }
        public int RetryAttempt { get; set; }
    }
}