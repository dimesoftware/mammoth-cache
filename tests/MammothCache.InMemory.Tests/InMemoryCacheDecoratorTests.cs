using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace MammothCache.InMemory.Tests
{
    public class InMemoryCacheDecoratorTests
    {
        private readonly MemoryCache _memory = new(new MemoryCacheOptions());
        private readonly InMemoryCacheDecorator _cache;

        public InMemoryCacheDecoratorTests()
        {
            _cache = new InMemoryCacheDecorator(_memory);
        }

        [Fact]
        public void Constructor_KeepsTheGivenCache()
        {
            Assert.Same(_memory, _cache.Cache);
        }

        [Fact]
        public void Cache_CanBeReplaced()
        {
            MemoryCache other = new(new MemoryCacheOptions());
            _cache.Set("customer", new Customer { Name = "Customer 1" });

            _cache.Cache = other;

            Assert.False(_cache.Contains("customer"));
        }

        [Fact]
        public async Task GetAsync_Hit_ShouldReturnData()
        {
            _cache.Set("customers", new List<Customer> { new() { Name = "Customer 1" } });

            IEnumerable<Customer>? customers = await _cache.GetAsync<IEnumerable<Customer>>("customers");

            Assert.Single(customers!);
        }

        [Fact]
        public void Get_Miss_ReturnsNullForAReferenceType()
        {
            Assert.Null(_cache.Get<Customer>("missing"));
        }

        [Fact]
        public void Get_Miss_ReturnsDefaultForAValueType()
        {
            Assert.Equal(0, _cache.Get<int>("missing"));
            Assert.Equal(default, _cache.Get<DateTime>("missing"));
            Assert.Null(_cache.Get<int?>("missing"));
        }

        [Fact]
        public async Task GetAsync_Miss_ReturnsDefault()
        {
            Assert.Null(await _cache.GetAsync<Customer>("missing"));
            Assert.Equal(0, await _cache.GetAsync<int>("missing"));
        }

        [Theory]
        [InlineData(42)]
        [InlineData(-1)]
        [InlineData(int.MaxValue)]
        public void Set_Int_RoundTrips(int value)
        {
            _cache.Set("number", value);

            Assert.Equal(value, _cache.Get<int>("number"));
        }

        [Theory]
        [InlineData("plain")]
        [InlineData("")]
        [InlineData("with \"quotes\" and \\ backslash")]
        [InlineData("üñíçødé ✓")]
        public void Set_String_RoundTrips(string value)
        {
            _cache.Set("text", value);

            Assert.Equal(value, _cache.Get<string>("text"));
        }

        [Fact]
        public void Set_Bool_RoundTrips()
        {
            _cache.Set("flag", true);

            Assert.True(_cache.Get<bool>("flag"));
        }

        [Fact]
        public void Set_DecimalAndDate_RoundTrip()
        {
            DateTime placedOn = new(2026, 12, 17, 9, 30, 0, DateTimeKind.Utc);
            _cache.Set("order", new Order { Number = 7, Amount = 1234.56m, PlacedOn = placedOn });

            Order? order = _cache.Get<Order>("order");

            Assert.Equal(7, order!.Number);
            Assert.Equal(1234.56m, order.Amount);
            Assert.Equal(placedOn, order.PlacedOn);
        }

        [Fact]
        public void Set_Guid_RoundTrips()
        {
            Guid id = Guid.NewGuid();
            _cache.Set("id", id);

            Assert.Equal(id, _cache.Get<Guid>("id"));
        }

        [Fact]
        public void Set_NestedObjects_RoundTrip()
        {
            Customer customer = new() { Name = "Customer 1", Age = 40, Orders = [new() { Number = 1, Amount = 10 }, new() { Number = 2, Amount = 20 }] };
            _cache.Set("customer", customer);

            Customer? cached = _cache.Get<Customer>("customer");

            Assert.Equal("Customer 1", cached!.Name);
            Assert.Equal(40, cached.Age);
            Assert.Equal([1, 2], cached.Orders.Select(x => x.Number));
        }

        [Fact]
        public void Set_Dictionary_RoundTrips()
        {
            _cache.Set("lookup", new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 });

            Dictionary<string, int>? lookup = _cache.Get<Dictionary<string, int>>("lookup");

            Assert.Equal(2, lookup!["b"]);
        }

        [Fact]
        public void Set_EmptyList_RoundTripsAsEmpty()
        {
            _cache.Set("customers", new List<Customer>());

            Assert.Empty(_cache.Get<List<Customer>>("customers")!);
        }

        [Fact]
        public void Set_StoresACopy_LaterChangesToTheObjectDoNotLeakIn()
        {
            Customer customer = new() { Name = "Customer 1" };
            _cache.Set("customer", customer);

            customer.Name = "Changed";

            Assert.Equal("Customer 1", _cache.Get<Customer>("customer")!.Name);
        }

        [Fact]
        public void Get_ReturnsANewInstanceEveryTime()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" });

            Assert.NotSame(_cache.Get<Customer>("customer"), _cache.Get<Customer>("customer"));
        }

        [Fact]
        public void Set_StoresJsonText()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" });

            Assert.IsType<string>(_memory.Get("customer"));
        }

        [Fact]
        public void Set_LeavesNullPropertiesOut()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" });

            string json = (string)_memory.Get("customer")!;

            Assert.DoesNotContain("Email", json);
            Assert.DoesNotContain("Referrer", json);
        }

        [Fact]
        public void Set_WritesCompactJson()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" });

            string json = (string)_memory.Get("customer")!;

            Assert.DoesNotContain("\n", json);
            Assert.DoesNotContain(": ", json);
        }

        [Fact]
        public void Set_Cycle_IsIgnoredInsteadOfThrowing()
        {
            Customer customer = new() { Name = "Customer 1" };
            customer.Referrer = customer;

            _cache.Set("customer", customer);

            Customer? cached = _cache.Get<Customer>("customer");
            Assert.Equal("Customer 1", cached!.Name);
            Assert.Null(cached.Referrer);
        }

        [Fact]
        public void Set_NullValue_ReadsBackAsDefault()
        {
            _cache.Set<Customer?>("customer", null);

            Assert.True(_cache.Contains("customer"));
            Assert.Null(_cache.Get<Customer>("customer"));
        }

        [Fact]
        public void Set_SameKey_Overwrites()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" });
            _cache.Set("customer", new Customer { Name = "Customer 2" });

            Assert.Equal("Customer 2", _cache.Get<Customer>("customer")!.Name);
        }

        [Fact]
        public void Set_KeysAreCaseSensitive()
        {
            _cache.Set("Customer", 1);
            _cache.Set("customer", 2);

            Assert.Equal(1, _cache.Get<int>("Customer"));
            Assert.Equal(2, _cache.Get<int>("customer"));
        }

        [Fact]
        public void Set_KeysWithSeparatorsAndWildcards_AreKeptAsIs()
        {
            _cache.Set("tenant:1:customers*", 1);

            Assert.Equal(1, _cache.Get<int>("tenant:1:customers*"));
            Assert.False(_cache.Contains("tenant:1:customers"));
        }

        [Fact]
        public async Task SetAsync_CompletesSynchronouslyAndStores()
        {
            Task task = _cache.SetAsync("customer", new Customer { Name = "Customer 1" });

            Assert.True(task.IsCompletedSuccessfully);
            await task;
            Assert.True(_cache.Contains("customer"));
        }

        [Fact]
        public async Task SetAsync_ExpiresAt_CompletesSynchronouslyAndStores()
        {
            Task task = _cache.SetAsync("customer", new Customer { Name = "Customer 1" }, DateTimeOffset.UtcNow.AddMinutes(1));

            Assert.True(task.IsCompletedSuccessfully);
            await task;
            Assert.True(_cache.Contains("customer"));
        }

        [Fact]
        public void Get_AsADifferentCompatibleType_Works()
        {
            _cache.Set("customers", new List<Customer> { new() { Name = "Customer 1" } });

            Customer[]? customers = _cache.Get<Customer[]>("customers");

            Assert.Single(customers!);
        }

        [Fact]
        public void Get_AsAnIncompatibleType_Throws()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" });

            Assert.Throws<JsonException>(() => _cache.Get<int>("customer"));
        }

        [Fact]
        public void Get_EntryNotWrittenByTheDecorator_ReturnsDefault()
        {
            _memory.Set("foreign", new Customer { Name = "Customer 1" });

            Assert.Null(_cache.Get<Customer>("foreign"));
        }

        [Fact]
        public void Get_EntryWrittenAsTextElsewhere_IsRead()
        {
            _memory.Set("foreign", "{\"Name\":\"Customer 1\"}");

            Assert.Equal("Customer 1", _cache.Get<Customer>("foreign")!.Name);
        }

        [Fact]
        public void SetRaw_ArrayAsString_ShouldReturnArrayAsObjects()
        {
            _cache.SetRaw("customers", "[{\"Name\":\"Customer 1\"}]");

            Assert.Single(_cache.Get<IEnumerable<Customer>>("customers")!);
        }

        [Fact]
        public void SetRaw_StoresTheTextUnchanged()
        {
            const string json = "{ \"Name\" : \"Customer 1\" }";
            _cache.SetRaw("customer", json);

            Assert.Equal(json, _memory.Get("customer"));
        }

        [Fact]
        public void SetRaw_InvalidJson_ThrowsOnRead()
        {
            _cache.SetRaw("customer", "not json");

            Assert.Throws<JsonException>(() => _cache.Get<Customer>("customer"));
        }

        [Fact]
        public void SetRaw_EmptyText_ReadsBackAsDefault()
        {
            _cache.SetRaw("customer", "");

            Assert.True(_cache.Contains("customer"));
            Assert.Null(_cache.Get<Customer>("customer"));
        }

        [Fact]
        public void SetRaw_ThenSet_Overwrites()
        {
            _cache.SetRaw("customer", "{\"Name\":\"Customer 1\"}");
            _cache.Set("customer", new Customer { Name = "Customer 2" });

            Assert.Equal("Customer 2", _cache.Get<Customer>("customer")!.Name);
        }

        [Fact]
        public void Contains_Hit_IsTrue()
        {
            _cache.Set("customer", new Customer());

            Assert.True(_cache.Contains("customer"));
        }

        [Fact]
        public void Contains_Miss_IsFalse()
        {
            Assert.False(_cache.Contains("missing"));
        }

        [Fact]
        public void Contains_EntryNotWrittenByTheDecorator_IsTrue()
        {
            _memory.Set("foreign", 42);

            Assert.True(_cache.Contains("foreign"));
        }

        [Fact]
        public async Task ContainsAsync_MatchesContains()
        {
            _cache.Set("customer", new Customer());

            Assert.True(await _cache.ContainsAsync("customer"));
            Assert.False(await _cache.ContainsAsync("missing"));
        }

        [Fact]
        public void Remove_Exact_RemovesOnlyThatKey()
        {
            _cache.Set("customer", 1);
            _cache.Set("customers", 2);

            _cache.Remove("customer");

            Assert.False(_cache.Contains("customer"));
            Assert.True(_cache.Contains("customers"));
        }

        [Fact]
        public void Remove_Missing_DoesNotThrow()
        {
            _cache.Remove("missing");

            Assert.False(_cache.Contains("missing"));
        }

        [Fact]
        public void Remove_Wildcard_IsNotSupported()
        {
            _cache.Set("customer", 1);

            Assert.Throws<NotSupportedException>(() => _cache.Remove("cust", exactMatch: false));
            Assert.True(_cache.Contains("customer"));
        }

        [Fact]
        public async Task RemoveAsync_Exact_Removes()
        {
            _cache.Set("customer", 1);

            await _cache.RemoveAsync("customer");

            Assert.False(_cache.Contains("customer"));
        }

        [Fact]
        public async Task RemoveAsync_Wildcard_IsNotSupported()
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => _cache.RemoveAsync("cust", exactMatch: false));
        }

        [Fact]
        public async Task RemoveAsync_Many_RemovesEach()
        {
            _cache.Set("a", 1);
            _cache.Set("b", 2);
            _cache.Set("c", 3);

            await _cache.RemoveAsync(["a", "c"]);

            Assert.False(_cache.Contains("a"));
            Assert.True(_cache.Contains("b"));
            Assert.False(_cache.Contains("c"));
        }

        [Fact]
        public async Task RemoveAsync_ManyWithMissingKeys_RemovesTheRest()
        {
            _cache.Set("a", 1);

            await _cache.RemoveAsync(["missing", "a", "also-missing"]);

            Assert.False(_cache.Contains("a"));
        }

        [Fact]
        public async Task RemoveAsync_NoKeys_ChangesNothing()
        {
            _cache.Set("a", 1);

            await _cache.RemoveAsync([]);

            Assert.True(_cache.Contains("a"));
        }

        [Fact]
        public async Task RemoveAsync_ManyFromALazySequence_RemovesEach()
        {
            _cache.Set("key-1", 1);
            _cache.Set("key-2", 2);

            await _cache.RemoveAsync(Enumerable.Range(1, 2).Select(x => $"key-{x}"));

            Assert.False(_cache.Contains("key-1"));
            Assert.False(_cache.Contains("key-2"));
        }

        [Fact]
        public void TwoDecoratorsOnOneCache_ShareTheirEntries()
        {
            InMemoryCacheDecorator other = new(_memory);

            _cache.Set("customer", new Customer { Name = "Customer 1" });

            Assert.Equal("Customer 1", other.Get<Customer>("customer")!.Name);
        }

        [Fact]
        public void SerializationOptions_ReturnsAFreshInstance()
        {
            JsonSerializerOptions first = InMemoryCacheDecorator.SerializationOptions;
            first.WriteIndented = true;

            Assert.False(InMemoryCacheDecorator.SerializationOptions.WriteIndented);
            Assert.NotSame(first, InMemoryCacheDecorator.SerializationOptions);
        }

        [Fact]
        public void Set_ChangingTheReturnedSerializationOptions_DoesNotChangeWhatIsStored()
        {
            InMemoryCacheDecorator.SerializationOptions.WriteIndented = true;

            _cache.Set("customer", new Customer { Name = "Customer 1" });

            Assert.DoesNotContain("\n", (string)_memory.Get("customer")!);
        }

        [Fact]
        public async Task Set_ManyTypesInParallel_AllStored()
        {
            await Task.WhenAll(Enumerable.Range(0, 300).Select(i => Task.Run(() =>
            {
                if (i % 3 == 0)
                    _cache.Set($"key-{i}", new Customer { Name = $"Customer {i}" });
                else if (i % 3 == 1)
                    _cache.Set($"key-{i}", new Order { Number = i });
                else
                    _cache.Set($"key-{i}", new List<int> { i });
            })));

            Assert.Equal("Customer 0", _cache.Get<Customer>("key-0")!.Name);
            Assert.Equal(1, _cache.Get<Order>("key-1")!.Number);
            Assert.Equal([2], _cache.Get<List<int>>("key-2")!);
        }

        [Fact]
        public async Task Set_ManyKeysInParallel_AllStored()
        {
            await Task.WhenAll(Enumerable.Range(0, 500).Select(i => Task.Run(() => _cache.Set($"key-{i}", i))));

            for (int i = 0; i < 500; i++)
                Assert.Equal(i, _cache.Get<int>($"key-{i}"));
        }

        [Fact]
        public void ICache_ExposesEveryOperation()
        {
            ICache cache = _cache;

            cache.Set("a", 1);
            cache.Set("b", 2, TimeSpan.FromMinutes(1));
            cache.Set("c", 3, DateTimeOffset.UtcNow.AddMinutes(1));

            Assert.Equal(6, cache.Get<int>("a") + cache.Get<int>("b") + cache.Get<int>("c"));
        }
    }
}
