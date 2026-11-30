// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Model-based and index property tests for <see cref="InMemoryBlobCacheBase"/> driven by CsCheck.</summary>
public class InMemoryBlobCacheBaseTests
{
    /// <summary>Number of distinct keys commands pick from, small so commands collide.</summary>
    private const int KeyPool = 4;

    /// <summary>Largest command script length.</summary>
    private const int MaxCommands = 25;

    /// <summary>Number of values a payload seed can take.</summary>
    private const int SeedCount = 256;

    /// <summary>Number of type indexes, where zero is untyped.</summary>
    private const int TypeIndexCount = 3;

    /// <summary>Largest number of entries in a generated index state.</summary>
    private const int MaxStateEntries = 10;

    /// <summary>Largest number of bulk pairs.</summary>
    private const int MaxPairs = 8;

    /// <summary>Gap between the generated reference time and the expiry offsets, in seconds.</summary>
    private const int ExpiryOffsetSeconds = 5;

    /// <summary>Number of expiry offsets a generated index entry can have: none, before, at and after the reference time.</summary>
    private const int OffsetChoices = 4;

    /// <summary>Offset choice: no expiry.</summary>
    private const int OffsetNone = 0;

    /// <summary>Offset choice: before the reference time.</summary>
    private const int OffsetBefore = 1;

    /// <summary>Offset choice: exactly at the reference time.</summary>
    private const int OffsetAt = 2;

    /// <summary>Payload stored by index state entries.</summary>
    private static readonly byte[] StatePayload = [1];

    /// <summary>The reference time the generated index states are expired against.</summary>
    private static readonly DateTimeOffset StateNow = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Generator for consistent cache states with distinct keys.</summary>
    private static readonly Gen<List<StateEntry>> StateGen =
        Gen.Select(Gen.Int[0, TypeIndexCount - 1], Gen.Int[0, OffsetChoices - 1])
            .List[0, MaxStateEntries]
            .Select(static pairs => pairs.Select(static (pair, index) => new StateEntry($"key{index}", pair.Item1, pair.Item2)).ToList());

    /// <summary>Generator for command scripts the in-memory cache can run against a controlled clock.</summary>
    private static readonly Gen<List<CacheCommand>> ScriptGen =
        Gen.Select(
                Gen.Int[0, (int)CacheCommandKind.Advance],
                Gen.Int[0, KeyPool - 1],
                Gen.Int[1, KeyPool - 1],
                Gen.Int[0, TypeIndexCount - 1],
                Gen.Bool,
                Gen.Int[CacheCommand.ExpiryNone, CacheCommand.ExpiryLater],
                Gen.Int[0, SeedCount - 1])
            .Select(static values => ToCommand(values.Item1, values.Item2, values.Item3, values.Item4, values.Item5, values.Item6, values.Item7))
            .List[1, MaxCommands];

    /// <summary>The in-memory cache matches the reference model for any command script, including untyped writes over typed keys and expiry.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task InMemoryCacheShouldMatchTheModel() =>
        ScriptGen.SampleAsync(async static script =>
        {
            var clock = new BlobCacheModelClock(StateNow);
            var model = new BlobCacheModel(new(StateNow), typedKeyOperationsFilterByType: false);
            using var cache = new InMemoryBlobCache(CreateSequencer(clock), new SystemJsonSerializer());

            foreach (var command in script)
            {
                var actual = await BlobCacheCommandRunner.RunAsync(cache, clock, command);
                var expected = model.Apply(command);
                await Assert.That(actual).IsEqualTo(expected).Because(command.Describe());
                var creationTimes = await RecordingObserver<(string Key, DateTimeOffset? Time)>.CollectAsync(cache.GetCreatedAt(command.Keys));
                await Assert.That(creationTimes.SequenceEqual(command.Keys.Select(key => (key, model.CreatedAt(key))))).IsTrue();
            }

            for (var type = 0; type < TypeIndexCount; type++)
            {
                var listKeys = new CacheCommand(CacheCommandKind.GetAllKeys, [], type, false, CacheCommand.ExpiryNone, 0);
                await Assert.That(await BlobCacheCommandRunner.RunAsync(cache, clock, listKeys)).IsEqualTo(model.Apply(listKeys));
            }
        });

    /// <summary>Untyped writes remove replaced keys from their former type bucket.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task UntypedOverwriteShouldRemoveThePreviousType() =>
        Gen.Select(Gen.Int[1, TypeIndexCount - 1], Gen.Byte.Array[0, KeyPool], Gen.Bool)
            .SampleAsync(async static tuple =>
            {
                var (typeIndex, value, bulk) = tuple;
                var type = CacheCommand.TypeFor(typeIndex);
                using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
                await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert("key", value, type))).IsNull();
                var overwrite = bulk ? cache.Insert([KeyValuePair.Create("key", value)]) : cache.Insert("key", value);
                await Assert.That(await RecordingObserver<RxVoid>.RunAsync(overwrite)).IsNull();

                await Assert.That(await RecordingObserver<string>.CollectAsync(cache.GetAllKeys(type))).IsEmpty();
                await Assert.That(await RecordingObserver<KeyValuePair<string, byte[]>>.CollectAsync(cache.GetAll(type))).IsEmpty();
                await Assert.That(await RecordingObserver<string>.CollectAsync(cache.GetAllKeys())).IsEquivalentTo(["key"]);
            });

    /// <summary>Vacuum removes a row that expires at the current instant.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task VacuumShouldRemoveTheExactExpiryBoundary() =>
        Gen.Byte.Array[0, MaxPairs].SampleAsync(async static value =>
        {
            var clock = new BlobCacheModelClock(StateNow);
            using var cache = new InMemoryBlobCache(CreateSequencer(clock), new SystemJsonSerializer());
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert("key", value, StateNow))).IsNull();
            await Assert.That((await RecordingObserver<DateTimeOffset?>.CollectAsync(cache.GetCreatedAt("key"))).Single()).IsEqualTo(StateNow);

            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Vacuum())).IsNull();

            await Assert.That((await RecordingObserver<DateTimeOffset?>.CollectAsync(cache.GetCreatedAt("key"))).Single()).IsNull();
        });

    /// <summary>Empty bulk inserts use the cached completion signal with or without a type.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task EmptyBulkInsertShouldUseTheCachedCompletion() =>
        Gen.Int[1, TypeIndexCount - 1].SampleAsync(async static typeIndex =>
        {
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            await Assert.That(ReferenceEquals(cache.Insert([]), cache.Flush())).IsTrue();
            await Assert.That(ReferenceEquals(cache.Insert([], CacheCommand.TypeFor(typeIndex)), cache.Flush())).IsTrue();
        });

    /// <summary>A bulk insert with repeated keys keeps the last value for each key.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task BulkInsertShouldKeepTheLastValueForRepeatedKeys() =>
        Gen.Select(Gen.Int[0, KeyPool - 1], Gen.Byte.Array[0, KeyPool]).List[1, MaxPairs]
            .SampleAsync(async static pairs =>
            {
                using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
                var expected = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                foreach (var (key, value) in pairs)
                {
                    expected[$"key{key}"] = value;
                }

                await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert(pairs.Select(static pair => KeyValuePair.Create($"key{pair.Item1}", pair.Item2)).ToList()))).IsNull();

                foreach (var (key, value) in expected)
                {
                    var read = await RecordingObserver<byte[]?>.CollectAsync(cache.Get(key));
                    await Assert.That(read.Single()!.SequenceEqual(value)).IsTrue();
                }
            });

    /// <summary>The in-memory cache ignores the type on typed single-key reads, unlike SQLite which filters by it.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task TypedGetShouldIgnoreTheTypeInMemory() =>
        Gen.Select(Gen.Int[1, TypeIndexCount - 1], Gen.Int[1, TypeIndexCount - 1], Gen.Byte.Array[0, KeyPool])
            .SampleAsync(async static tuple =>
            {
                var (storedType, askedType, value) = tuple;
                using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
                await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert("key", value, CacheCommand.TypeFor(storedType)))).IsNull();

                var read = await RecordingObserver<byte[]?>.CollectAsync(cache.Get("key", CacheCommand.TypeFor(askedType)));

                await Assert.That(read.Single()!.SequenceEqual(value)).IsTrue();
            });

    /// <summary>Both vacuum variants drop exactly the entries expired at the cutoff and leave identical caches and type indexes.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task VacuumVariantsShouldAgreeOnTheSurvivingState() =>
        StateGen.SampleAsync(async static state =>
        {
            var (cacheA, indexA, _) = BuildState(state);
            var (cacheB, indexB, reverseB) = BuildState(state);
            var now = StateNow;

            InMemoryBlobCacheBase.VacuumExpiredEntries(cacheA, indexA, now);
            InMemoryBlobCacheBase.VacuumExpiredEntriesFast(cacheB, indexB, reverseB, now);

            var expected = state.Where(static entry => !IsExpired(entry)).Select(static entry => entry.Key).Order(StringComparer.Ordinal).ToList();
            await Assert.That(cacheA.Keys.Order(StringComparer.Ordinal).SequenceEqual(expected)).IsTrue();
            await Assert.That(cacheB.Keys.Order(StringComparer.Ordinal).SequenceEqual(expected)).IsTrue();
            await Assert.That(SameIndex(indexA, indexB)).IsTrue();
            await Assert.That(reverseB.Keys.All(cacheB.ContainsKey)).IsTrue();
        });

    /// <summary>The expired-key scan returns exactly the keys whose expiry is at or before the cutoff.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task CollectExpiredKeysShouldMatchTheExpiryFilter() =>
        StateGen.SampleAsync(async static state =>
        {
            var (cache, _, _) = BuildState(state);

            var actual = InMemoryBlobCacheBase.CollectExpiredKeys(cache, StateNow).Order(StringComparer.Ordinal);
            var expected = state.Where(IsExpired).Select(static entry => entry.Key).Order(StringComparer.Ordinal);

            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Removing a key through the reverse map clears exactly its own set and its reverse entry, and the all-sets removal clears every set.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task TypeIndexRemovalShouldTouchOnlyTheOwningSet() =>
        Gen.Select(StateGen, Gen.Int[0, MaxStateEntries])
            .SampleAsync(async static tuple =>
            {
                var (state, pick) = tuple;
                var entry = state.Count == 0 ? new StateEntry("absent", 0, 0) : state[pick % state.Count];
                var key = entry.Key;
                var (_, indexFast, reverse) = BuildState(state);
                var (_, indexAll, _) = BuildState(state);
                var before = indexFast.ToDictionary(static pair => pair.Key, static pair => pair.Value.Count);

                InMemoryBlobCacheBase.RemoveKeyFromTypeIndexFast(indexFast, reverse, key);
                InMemoryBlobCacheBase.RemoveKeyFromAllTypeIndexes(indexAll, key);

                await Assert.That(reverse.ContainsKey(key)).IsFalse();
                await Assert.That(indexFast.Values.Any(set => set.Contains(key))).IsFalse();
                await Assert.That(indexAll.Values.Any(set => set.Contains(key))).IsFalse();
                foreach (var (type, set) in indexFast)
                {
                    var removedHere = entry.TypeIndex != 0 && type == CacheCommand.TypeFor(entry.TypeIndex);
                    await Assert.That(set.Count).IsEqualTo(before[type] - (removedHere ? 1 : 0));
                }
            });

    /// <summary>Builds a command from generated numbers, keeping the two keys distinct and mapping the expiry choice.</summary>
    /// <param name="kind">The command kind number.</param>
    /// <param name="firstKey">The first key number.</param>
    /// <param name="keyGap">The distance to the second key, so the keys differ.</param>
    /// <param name="typeIndex">The type index.</param>
    /// <param name="bulk">Whether to use the multi-key overload.</param>
    /// <param name="expiryChoice">The expiry mode.</param>
    /// <param name="seed">The payload seed.</param>
    /// <returns>The command.</returns>
    private static CacheCommand ToCommand(int kind, int firstKey, int keyGap, int typeIndex, bool bulk, int expiryChoice, int seed)
    {
        var commandKind = (CacheCommandKind)kind;
        var effectiveType = commandKind == CacheCommandKind.GetAll ? Math.Max(1, typeIndex) : typeIndex;
        return new(commandKind, [$"key{firstKey}", $"key{(firstKey + keyGap) % KeyPool}"], effectiveType, bulk, expiryChoice, seed);
    }

    /// <summary>Builds the cache, type index and reverse map for a generated state.</summary>
    /// <param name="state">The generated entries.</param>
    /// <returns>The three structures the vacuum helpers work on.</returns>
    private static (Dictionary<string, CacheEntry> Cache, Dictionary<Type, HashSet<string>> Index, Dictionary<string, Type> Reverse) BuildState(List<StateEntry> state)
    {
        Dictionary<string, CacheEntry> cache = [with(StringComparer.Ordinal)];
        Dictionary<Type, HashSet<string>> index = [];
        Dictionary<string, Type> reverse = [with(StringComparer.Ordinal)];

        foreach (var entry in state)
        {
            var type = entry.TypeIndex == 0 ? null : CacheCommand.TypeFor(entry.TypeIndex);
            cache[entry.Key] = new(entry.Key, type?.FullName, StatePayload, StateNow, ExpiryOf(entry));
            if (type is null)
            {
                continue;
            }

            ref var set = ref CollectionsMarshal.GetValueRefOrAddDefault(index, type, out _);
            set ??= [with(StringComparer.Ordinal)];
            _ = set.Add(entry.Key);
            reverse[entry.Key] = type;
        }

        return (cache, index, reverse);
    }

    /// <summary>Resolves an entry's expiry offset choice against the reference time.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The absolute expiry, or <see langword="null"/>.</returns>
    private static DateTimeOffset? ExpiryOf(StateEntry entry) => entry.Offset switch
    {
        OffsetNone => null,
        OffsetBefore => StateNow - TimeSpan.FromSeconds(ExpiryOffsetSeconds),
        OffsetAt => StateNow,
        _ => StateNow + TimeSpan.FromSeconds(ExpiryOffsetSeconds),
    };

    /// <summary>Whether an entry has expired at the reference time.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns><see langword="true"/> when its expiry is at or before the reference time.</returns>
    private static bool IsExpired(StateEntry entry) => ExpiryOf(entry) <= StateNow;

    /// <summary>Compares two type indexes by their key sets, ignoring empty sets.</summary>
    /// <param name="left">The first index.</param>
    /// <param name="right">The second index.</param>
    /// <returns>Whether they hold the same keys per type.</returns>
    private static bool SameIndex(Dictionary<Type, HashSet<string>> left, Dictionary<Type, HashSet<string>> right) =>
        left.Count(static pair => pair.Value.Count > 0) == right.Count(static pair => pair.Value.Count > 0)
        && left.All(pair => pair.Value.Count == 0 || (right.TryGetValue(pair.Key, out var other) && other.SetEquals(pair.Value)));

    /// <summary>Creates an immediate scheduler using the supplied wall clock.</summary>
    /// <param name="clock">The test clock.</param>
    /// <returns>The scheduler.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#if REACTIVE_SHIM
    private static ClockScheduler CreateSequencer(BlobCacheModelClock clock) => new(clock);
#else
    private static ImmediateSequencer CreateSequencer(BlobCacheModelClock clock) => new(clock);
#endif

    /// <summary>One generated entry of a consistent cache state.</summary>
    /// <param name="Key">The key.</param>
    /// <param name="TypeIndex">The type index, where zero is untyped.</param>
    /// <param name="Offset">The expiry offset choice.</param>
    private readonly record struct StateEntry(string Key, int TypeIndex, int Offset);

#if REACTIVE_SHIM
    /// <summary>Adapts the test clock to the System.Reactive scheduler contract.</summary>
    /// <param name="clock">The test clock.</param>
    private sealed class ClockScheduler(BlobCacheModelClock clock) : ISequencer
    {
        /// <inheritdoc/>
        public DateTimeOffset Now => clock.Now;

        /// <inheritdoc/>
        public IDisposable Schedule<TState>(TState state, Func<ISequencer, TState, IDisposable> action) => action(this, state);

        /// <inheritdoc/>
        public IDisposable Schedule<TState>(TState state, TimeSpan dueTime, Func<ISequencer, TState, IDisposable> action) =>
            dueTime <= TimeSpan.Zero ? Schedule(state, action) : throw new NotSupportedException();

        /// <inheritdoc/>
        public IDisposable Schedule<TState>(TState state, DateTimeOffset dueTime, Func<ISequencer, TState, IDisposable> action) =>
            Schedule(state, dueTime - Now, action);
    }
#endif
}
