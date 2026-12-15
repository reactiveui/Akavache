# Akavache Performance Guide

How to keep Akavache fast, and how to measure it.

## Choose the serializer

Use `System.Text.Json` for new applications. Use the Newtonsoft serializers only to read data that was written with them.

```csharp
AppBuilder.CreateSplatBuilder()
    .WithAkavacheCacheDatabase<SystemJsonSerializer>(builder =>
        builder.WithApplicationName("MyApp")
               .WithSqliteProvider()
               .WithSqliteDefaults());
```

BSON serializers (`SystemJsonBsonSerializer`, `NewtonsoftBsonSerializer`) suit objects that carry a lot of binary data. Measure with your own data before you switch.

## Use bulk operations

Insert, read and invalidate many items in one call rather than in a loop.

```csharp
// One round trip
await CacheDatabase.UserAccount.InsertObjects(manyItems);
var results = await CacheDatabase.UserAccount.GetObjects<MyData>(keys).ToList();

// One round trip per item, which is much slower
foreach (var item in items)
{
    await CacheDatabase.UserAccount.InsertObject($"key_{item.Id}", item);
}
```

## Choose the cache

| Cache | Use it for |
|-------|------------|
| `InMemory` | Data you read often and can lose when the app closes |
| `LocalMachine` | Cached API responses and downloads |
| `UserAccount` | User settings and preferences |
| `Secure` | Passwords and tokens. It needs `Akavache.EncryptedSqlite3` or your own `ISecureBlobCache` |

## Set expiration times

Expire cached data, and leave user settings without an expiry.

```csharp
await CacheDatabase.LocalMachine.InsertObject("api_cache", apiData, DateTimeOffset.Now.AddHours(1));
await CacheDatabase.UserAccount.InsertObject("user_preferences", preferences);
```

To keep an entry alive for longer, call `UpdateExpiration`. It changes the expiry without serializing the object again.

```csharp
await cache.UpdateExpiration("key", newExpiration);
```

## Fetch on a miss

`GetOrFetchObject` reads the cache and only calls your fetch function when the entry is missing.

```csharp
var weather = await CacheDatabase.LocalMachine.GetOrFetchObject(
    "weather",
    () => weatherApi.GetCurrentWeather(),
    DateTimeOffset.Now.AddMinutes(30));
```

## Keep objects small

- Read with a specific type, such as `GetObject<SpecificType>`, rather than a `Type` argument.
- Split very large objects into smaller entries.
- Compress large blobs before you insert them.

## Keep the database small

```csharp
// Remove expired entries and compact the file
await cache.Vacuum();

// Drop a whole type you no longer need
await cache.InvalidateAllObjects<TemporaryData>();
```

## Initialize once and shut down

Build the cache once at startup. Call `Shutdown` when the application exits so pending writes reach the disk.

```csharp
await CacheDatabase.Shutdown();
```

## Benchmark your application

Use [BenchmarkDotNet](https://benchmarkdotnet.org/). .NET 11 needs the 0.16 preview.

```csharp
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net10_0)]
[SimpleJob(RuntimeMoniker.Net11_0)]
public class CacheBenchmarks
{
    private IBlobCache _cache = null!;
    private Dictionary<string, TestData> _testData = null!;

    [GlobalSetup]
    public void Setup()
    {
        _cache = new InMemoryBlobCache(new SystemJsonSerializer());
        _testData = GenerateTestData(1000);
    }

    [Benchmark]
    public async Task InsertObjects() => await _cache.InsertObjects(_testData);
}
```

## Run the Akavache benchmarks

You need the .NET 11 SDK and the .NET 10 runtime.

```bash
cd src/benchmarks/Akavache.Benchmarks
dotnet run -c Release -f net11.0 -- --filter "*"
```

A full run takes a long time. Pass a narrower filter, such as `"*CacheDatabaseReadBenchmarks*"`, to run one group.

## Next steps

- [Review best practices](./best-practices.md)
- [Check the troubleshooting guide](./troubleshooting/troubleshooting-guide.md)
- [Explore platform notes](./platform-notes.md)
