namespace MammothCache.InMemory.Tests
{
    public class Customer
    {
        public string? Name { get; set; }

        public string? Email { get; set; }

        public int Age { get; set; }

        public List<Order> Orders { get; set; } = [];

        public Customer? Referrer { get; set; }
    }
}
