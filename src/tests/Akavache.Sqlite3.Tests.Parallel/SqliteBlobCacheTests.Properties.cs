// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Model-based property tests for <see cref="SqliteBlobCache"/> driven by CsCheck.</summary>
public partial class SqliteBlobCacheTests
{
    /// <summary>Number of distinct keys commands pick from, small so commands collide.</summary>
    private const int KeyPool = 4;

    /// <summary>Largest command script length.</summary>
    private const int MaxCommands = 20;

    /// <summary>Number of values a payload seed can take.</summary>
    private const int SeedCount = 256;

    /// <summary>Number of type indexes, where zero is untyped.</summary>
    private const int TypeIndexCount = 3;

    /// <summary>Iterations for properties that open a database file per iteration.</summary>
    private const int FileIterations = 25;

    /// <summary>Largest number of keys inserted together in the creation time check.</summary>
    private const int MaxBulkKeys = 6;

    /// <summary>Largest clock advance in seconds for the creation time check.</summary>
    private const int MaxAdvanceSeconds = 20;

    /// <summary>Payload stored by the creation time check.</summary>
    private static readonly byte[] SinglePayload = [1];

    /// <summary>The start of the property clock.</summary>
    private static readonly DateTimeOffset ClockStart = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Generator for command scripts.</summary>
    private static readonly Gen<List<CacheCommand>> ScriptGen =
        Gen.Select(
                Gen.Int[0, (int)CacheCommandKind.Advance],
                Gen.Int[0, KeyPool - 1],
                Gen.Int[0, KeyPool - 1],
                Gen.Int[0, TypeIndexCount - 1],
                Gen.Bool,
                Gen.Int[CacheCommand.ExpiryNone, CacheCommand.ExpiryLater],
                Gen.Int[0, SeedCount - 1])
            .Select(static values => ToCommand(values.Item1, values.Item2, values.Item3, values.Item4, values.Item5, values.Item6, values.Item7))
            .List[0, MaxCommands];

    /// <summary>Over a real SQLite file, any command script gives the same results as the reference model.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task SqliteConnectionShouldMatchTheModel() =>
        ScriptGen.SampleAsync(AssertScriptOnFileAsync, iter: FileIterations);

    /// <summary>Over the in-memory test double, any command script gives the same results as the reference model, so the double matches the real connection.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task InMemoryConnectionShouldMatchTheModel() =>
        ScriptGen.SampleAsync(static script => AssertScriptAsync(CreateInMemoryCache(), script));

    /// <summary>A bulk insert stamps every key with the same creation time.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task BulkInsertShouldStampEveryKeyWithTheSameCreationTime() =>
        Gen.Select(Gen.Int[1, MaxBulkKeys], Gen.Int[0, MaxAdvanceSeconds])
            .SampleAsync(async static tuple =>
            {
                var (count, advance) = tuple;
                var clock = new SqliteBlobCacheModelClock(ClockStart);
                using var cache = CreateInMemoryCache();
                cache.Clock = clock;
                var keys = Enumerable.Range(0, count).Select(static i => $"key{i}").ToList();

                clock.Advance(TimeSpan.FromSeconds(advance));
                _ = await RecordingObserver<RxVoid>.RunAsync(cache.Insert(keys.Select(static key => KeyValuePair.Create(key, SinglePayload)), (DateTimeOffset?)null));
                var created = await RecordingObserver<(string Key, DateTimeOffset? Time)>.CollectAsync(cache.GetCreatedAt(keys));

                await Assert.That(created.Count).IsEqualTo(count);
                foreach (var (_, time) in created)
                {
                    await Assert.That(time).IsEqualTo(clock.Now);
                }
            });

    /// <summary>A blank key fails through the observable with ArgumentNullException instead of throwing from the call.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task BlankKeyShouldFailThroughTheObservable() =>
        Gen.Int[0, KeyPool]
            .SampleAsync(async static length =>
            {
                using var cache = CreateInMemoryCache();

                await Assert.That(await RecordingObserver<byte[]?>.RunAsync(cache.Get(new string(' ', length)))).IsTypeOf<ArgumentNullException>();
            });

    /// <summary>After disposal every operation fails through its observable with ObjectDisposedException.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DisposedCacheShouldFailEveryOperationThroughTheObservable() =>
        Gen.String.AlphaNumeric.Where(static key => key.Length > 0)
            .SampleAsync(async static key =>
            {
                var cache = CreateInMemoryCache();
                cache.Dispose();

                foreach (var error in await RunAllOperationsAsync(cache, key))
                {
                    await Assert.That(error).IsTypeOf<ObjectDisposedException>();
                }
            });

    /// <summary>Creates a cache over the in-memory connection.</summary>
    /// <returns>The cache.</returns>
    private static SqliteBlobCache CreateInMemoryCache() =>
        new(new InMemoryAkavacheConnection(), new SystemJsonSerializer(), ImmediateSequencer.Instance);

    /// <summary>Builds a command from generated numbers, forcing a type onto commands that require one.</summary>
    /// <param name="kind">The command kind number.</param>
    /// <param name="firstKey">The first key number.</param>
    /// <param name="secondKey">The second key number.</param>
    /// <param name="typeIndex">The type index.</param>
    /// <param name="bulk">Whether to use the multi-key overload.</param>
    /// <param name="expiryMode">The expiry mode.</param>
    /// <param name="seed">The payload seed.</param>
    /// <returns>The command.</returns>
    private static CacheCommand ToCommand(int kind, int firstKey, int secondKey, int typeIndex, bool bulk, int expiryMode, int seed)
    {
        var commandKind = (CacheCommandKind)kind;
        var effectiveType = commandKind == CacheCommandKind.GetAll ? Math.Max(1, typeIndex) : typeIndex;
        return new(commandKind, [$"key{firstKey}", $"key{secondKey}"], effectiveType, bulk, expiryMode, seed);
    }

    /// <summary>Calls one overload of every cache operation and returns the error each reported.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="key">A key.</param>
    /// <returns>The errors, one per operation.</returns>
    private static async Task<List<Exception?>> RunAllOperationsAsync(SqliteBlobCache cache, string key)
    {
        var type = typeof(string);
        byte[] data = [1];
        string[] keys = [key];
        KeyValuePair<string, byte[]>[] pairs = [new(key, data)];

        return
        [
            await RecordingObserver<byte[]?>.RunAsync(cache.Get(key)),
            await RecordingObserver<byte[]>.RunAsync(cache.Get(key, type)),
            await RecordingObserver<KeyValuePair<string, byte[]>>.RunAsync(cache.Get(keys)),
            await RecordingObserver<KeyValuePair<string, byte[]>>.RunAsync(cache.GetAll(type)),
            await RecordingObserver<string>.RunAsync(cache.GetAllKeys()),
            await RecordingObserver<string>.RunAsync(cache.GetAllKeys(type)),
            await RecordingObserver<DateTimeOffset?>.RunAsync(cache.GetCreatedAt(key)),
            await RecordingObserver<RxVoid>.RunAsync(cache.Insert(key, data)),
            await RecordingObserver<RxVoid>.RunAsync(cache.Insert(pairs, type)),
            await RecordingObserver<RxVoid>.RunAsync(cache.Invalidate(key)),
            await RecordingObserver<RxVoid>.RunAsync(cache.Invalidate(keys, type)),
            await RecordingObserver<RxVoid>.RunAsync(cache.InvalidateAll()),
            await RecordingObserver<RxVoid>.RunAsync(cache.UpdateExpiration(key, (DateTimeOffset?)null)),
            await RecordingObserver<RxVoid>.RunAsync(cache.Vacuum()),
            await RecordingObserver<RxVoid>.RunAsync(cache.Flush()),
        ];
    }

    /// <summary>Runs a script against a cache on a fresh temporary SQLite file.</summary>
    /// <param name="script">The commands.</param>
    /// <returns>A task.</returns>
    private static async Task AssertScriptOnFileAsync(List<CacheCommand> script)
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var fileName = Path.Combine(path, $"{Guid.NewGuid():N}.db");
            await AssertScriptAsync(new(fileName, new SystemJsonSerializer(), ImmediateSequencer.Instance), script);
        }
    }

    /// <summary>Runs a script against a cache and the model and compares the transcripts, then disposes the cache.</summary>
    /// <param name="cache">The cache under test.</param>
    /// <param name="script">The commands.</param>
    /// <returns>A task.</returns>
    private static async Task AssertScriptAsync(SqliteBlobCache cache, List<CacheCommand> script)
    {
        var clock = new SqliteBlobCacheModelClock(ClockStart);
        var model = new SqliteBlobCacheModel(new(ClockStart));
        cache.Clock = clock;
        try
        {
            foreach (var command in script)
            {
                var actual = await RunCommandAsync(cache, clock, command);
                await Assert.That(actual).IsEqualTo(model.Apply(command));
            }
        }
        finally
        {
            cache.Dispose();
        }
    }

    /// <summary>Executes one command against the cache and returns its transcript line.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="clock">The cache's clock.</param>
    /// <param name="command">The command.</param>
    /// <returns>The transcript line.</returns>
    private static Task<string> RunCommandAsync(SqliteBlobCache cache, SqliteBlobCacheModelClock clock, CacheCommand command) =>
        command.Kind switch
        {
            CacheCommandKind.Insert or CacheCommandKind.InsertBulk => WriteAsync(InsertOverload(cache, clock, command)),
            CacheCommandKind.GetOne or CacheCommandKind.GetMany or CacheCommandKind.GetAll or CacheCommandKind.GetAllKeys => ReadAsync(cache, command),
            CacheCommandKind.Invalidate => WriteAsync(InvalidateOverload(cache, command)),
            CacheCommandKind.InvalidateAll => WriteAsync(command.Typed ? cache.InvalidateAll(CacheCommand.TypeFor(command.TypeIndex)) : cache.InvalidateAll()),
            CacheCommandKind.UpdateExpiration => WriteAsync(UpdateOverload(cache, clock, command)),
            CacheCommandKind.Vacuum => WriteAsync(cache.Vacuum()),
            _ => AdvanceAsync(clock, command),
        };

    /// <summary>Moves the cache's clock and returns the transcript line.</summary>
    /// <param name="clock">The clock.</param>
    /// <param name="command">The advance command.</param>
    /// <returns>The line.</returns>
    private static Task<string> AdvanceAsync(SqliteBlobCacheModelClock clock, CacheCommand command)
    {
        clock.Advance(TimeSpan.FromSeconds(command.AdvanceSeconds));
        return Task.FromResult("ok");
    }

    /// <summary>Picks the Insert overload the command describes.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="clock">The cache's clock.</param>
    /// <param name="command">The command.</param>
    /// <returns>The observable.</returns>
    private static IObservable<RxVoid> InsertOverload(SqliteBlobCache cache, SqliteBlobCacheModelClock clock, CacheCommand command)
    {
        var expiry = command.ExpiryFrom(clock.Now);
        var type = CacheCommand.TypeFor(command.TypeIndex);
        var pairs = command.Keys.Select((key, index) => KeyValuePair.Create(key, command.PayloadFor(index))).ToList();

        return (command.Kind == CacheCommandKind.InsertBulk, command.Typed) switch
        {
            (true, true) => cache.Insert(pairs, type, expiry),
            (true, false) => cache.Insert(pairs, expiry),
            (false, true) => cache.Insert(pairs[0].Key, pairs[0].Value, type, expiry),
            _ => cache.Insert(pairs[0].Key, pairs[0].Value, expiry),
        };
    }

    /// <summary>Picks the Invalidate overload the command describes.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="command">The command.</param>
    /// <returns>The observable.</returns>
    private static IObservable<RxVoid> InvalidateOverload(SqliteBlobCache cache, CacheCommand command)
    {
        var type = CacheCommand.TypeFor(command.TypeIndex);
        var keys = command.Keys;

        return (command.Bulk, command.Typed) switch
        {
            (true, true) => cache.Invalidate(keys, type),
            (true, false) => cache.Invalidate(keys),
            (false, true) => cache.Invalidate(keys[0], type),
            _ => cache.Invalidate(keys[0]),
        };
    }

    /// <summary>Picks the UpdateExpiration overload the command describes.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="clock">The cache's clock.</param>
    /// <param name="command">The command.</param>
    /// <returns>The observable.</returns>
    private static IObservable<RxVoid> UpdateOverload(SqliteBlobCache cache, SqliteBlobCacheModelClock clock, CacheCommand command)
    {
        var expiry = command.ExpiryFrom(clock.Now);
        var type = CacheCommand.TypeFor(command.TypeIndex);
        var keys = command.Keys;

        return (command.Bulk, command.Typed) switch
        {
            (true, true) => cache.UpdateExpiration(keys, type, expiry),
            (true, false) => cache.UpdateExpiration(keys, expiry),
            (false, true) => cache.UpdateExpiration(keys[0], type, expiry),
            _ => cache.UpdateExpiration(keys[0], expiry),
        };
    }

    /// <summary>Runs a read command and returns the transcript line.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="command">The read command.</param>
    /// <returns>The line.</returns>
    private static async Task<string> ReadAsync(SqliteBlobCache cache, CacheCommand command)
    {
        var type = CacheCommand.TypeFor(command.TypeIndex);

        switch (command.Kind)
        {
            case CacheCommandKind.GetOne:
            {
                var one = RecordingObserver<byte[]>.Attach(command.Typed ? cache.Get(command.Keys[0], type) : cache.Get(command.Keys[0])!);
                var error = await one.Completion;
                return error is null ? SqliteBlobCacheModel.FormatRows([KeyValuePair.Create(command.Keys[0], one.Items.Single())]) : error.GetType().Name;
            }

            case CacheCommandKind.GetMany:
            {
                return await ReadRowsAsync(command.Typed ? cache.Get(command.Keys, type) : cache.Get(command.Keys));
            }

            case CacheCommandKind.GetAll:
            {
                return await ReadRowsAsync(cache.GetAll(type));
            }

            default:
            {
                return SqliteBlobCacheModel.FormatKeys(await RecordingObserver<string>.CollectAsync(command.Typed ? cache.GetAllKeys(type) : cache.GetAllKeys()));
            }
        }
    }

    /// <summary>Runs a write and returns the transcript line.</summary>
    /// <param name="write">The write observable.</param>
    /// <returns>The line.</returns>
    private static async Task<string> WriteAsync(IObservable<RxVoid> write)
    {
        var error = await RecordingObserver<RxVoid>.RunAsync(write);
        return error is null ? "ok" : error.GetType().Name;
    }

    /// <summary>Reads key and value rows and returns the transcript line.</summary>
    /// <param name="read">The read observable.</param>
    /// <returns>The line.</returns>
    private static async Task<string> ReadRowsAsync(IObservable<KeyValuePair<string, byte[]>> read) =>
        SqliteBlobCacheModel.FormatRows(await RecordingObserver<KeyValuePair<string, byte[]>>.CollectAsync(read));
}
