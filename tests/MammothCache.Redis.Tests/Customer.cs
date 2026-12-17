namespace MammothCache.Redis.Tests
{
    public class Customer
    {
        public string? Name { get; set; }

        public string? Email { get; set; }

        public Customer? Referrer { get; set; }
    }
}
