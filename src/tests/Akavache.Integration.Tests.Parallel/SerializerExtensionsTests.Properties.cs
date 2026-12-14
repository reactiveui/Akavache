// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for bulk storage, typed scopes and refresh.</summary>
public partial class SerializerExtensionsTests
{
    /// <summary>Maximum number of generated bulk entries.</summary>
    private const int BulkPropertyCount = 16;

    /// <summary>Typed bulk operations round-trip the pairs; untyped bulk operations do not enter the type index.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BulkObjectOperationsShouldKeepTypeScopes() =>
        Gen.Int.Array[0, BulkPropertyCount].SampleAsync(async static values =>
        {
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            var pairs = values.Select(static (value, index) => KeyValuePair.Create($"typed:{index}", value)).ToList();
            var untyped = values.Select(static (value, index) => KeyValuePair.Create($"untyped:{index}", value)).ToList();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.InsertObjects(pairs))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.InsertAllObjects(untyped))).IsNull();
            var mixed = new Dictionary<string, object>(StringComparer.Ordinal) { ["text"] = "string", ["number"] = values.Length };
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.InsertObjects(mixed))).IsNull();

            var returned = await RecordingObserver<KeyValuePair<string, int>>.CollectAsync(cache.GetObjects<int>(pairs.Select(static pair => pair.Key)));
            var ints = await RecordingObserver<IEnumerable<int>>.CollectAsync(cache.GetAllObjects<int>());
            var typedKeys = await RecordingObserver<string>.CollectAsync(cache.GetAllKeysSafe<int>());
            var otherKeys = await RecordingObserver<string>.CollectAsync(cache.GetAllKeysSafe<string>());

            await Assert.That(returned).IsEquivalentTo(pairs);
            await Assert.That(ints.Single()).IsEquivalentTo(values.Append(values.Length));
            await Assert.That(typedKeys).IsEquivalentTo([.. pairs.Select(static pair => pair.Key), "number"]);
            await Assert.That(otherKeys).IsEquivalentTo(["text"]);
            var all = await RecordingObserver<string>.CollectAsync(cache.GetAllKeysSafe());
            await Assert.That(all).IsEquivalentTo([.. typedKeys, .. otherKeys, .. untyped.Select(static pair => pair.Key)]);
        });

    /// <summary>Rejected refresh values do not invalidate or overwrite the old entry, even if the predicate accepts null.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task RefreshShouldNotCacheTheDefaultOfARejectedValue() =>
        Gen.Int.SampleAsync(async static seed =>
        {
            const string entryName = "refresh";
            var cached = $"old {seed}";
            var fetched = $"new {seed}";
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.InsertObject(entryName, cached))).IsNull();
            using var pending = new Signal<string>();
            var validations = 0;
            var observer = RecordingObserver<string?>.Attach(cache.GetAndFetchLatest(
                entryName,
                () => pending,
                null,
                null,
                false,
                value =>
                {
                    validations++;
                    return value is null;
                }));

            pending.OnNext(fetched);
            pending.OnCompleted();
            await Assert.That(await observer.Completion).IsNull();
            await Assert.That(observer.Items.SequenceEqual([cached, null])).IsTrue();
            await Assert.That(validations).IsEqualTo(1);
            await Assert.That((await RecordingObserver<string?>.CollectAsync(cache.GetObject<string>(entryName))).Single()).IsEqualTo(cached);
        });

    /// <summary>Refresh returns the cached value first and updates it only after an accepted fetch.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task RefreshShouldFollowAConditionalFetchModel() =>
        Gen.Select(Gen.Int, Gen.Bool, Gen.Bool, Gen.Bool, Gen.Bool, Gen.Bool).SampleAsync(AssertRefreshAsync);

    /// <summary>Safe key enumeration drops missing keys and turns a backend failure into an empty stream.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task SafeKeysShouldFilterAndContainBackendFailures() =>
        Gen.String.AlphaNumeric.Array[0, BulkPropertyCount].SampleAsync(async static keys =>
        {
            string[] sample = [null!, string.Empty, .. keys];
            using var cache = new PropertyKeyCache(sample);
            var result = await RecordingObserver<string>.CollectAsync(cache.GetAllKeysSafe());
            await Assert.That(result.SequenceEqual(keys.Where(static entryName => !string.IsNullOrEmpty(entryName)))).IsTrue();
            await Assert.That(await RecordingObserver<string>.CollectAsync(cache.GetAllKeysSafe<int>())).IsEmpty();
        });

    /// <summary>Tests one combination of cache, fetch, validation and error decisions.</summary>
    /// <param name="sample">The generated conditions and value seed.</param>
    /// <returns>A task.</returns>
    private static async Task AssertRefreshAsync((int Seed, bool Cached, bool Fetch, bool Validate, bool Fail, bool Invalidate) sample)
    {
        const string entryName = "conditional";
        var previous = $"cached {sample.Seed}";
        var fetched = $"fetched {sample.Seed}";
        using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
        if (sample.Cached)
        {
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.InsertObject(entryName, previous))).IsNull();
        }

        var failure = new InvalidOperationException("fetch failed");
        var calls = 0;
        var result = RecordingObserver<string?>.Attach(cache.GetAndFetchLatest(
            entryName,
            () =>
            {
                calls++;
                return sample.Fail ? Signal.Throw<string>(failure) : Signal.Return(fetched);
            },
            _ => sample.Fetch,
            null,
            sample.Invalidate,
            _ => sample.Validate));

        var shouldFetch = !sample.Cached || sample.Fetch;
        var expectedFailure = shouldFetch && sample.Fail ? failure : null;
        var (expected, expectedStored) = ModelRefresh(sample, previous, fetched, shouldFetch);
        await Assert.That(await result.Completion).IsSameReferenceAs(expectedFailure);
        await Assert.That(calls).IsEqualTo(shouldFetch ? 1 : 0);
        await Assert.That(result.Items.SequenceEqual(expected)).IsTrue();
        var stored = RecordingObserver<string?>.Attach(cache.GetObject<string>(entryName));
        if (expectedStored is null)
        {
            await Assert.That(await stored.Completion).IsTypeOf<KeyNotFoundException>();
        }
        else
        {
            await Assert.That(await stored.Completion).IsNull();
            await Assert.That(stored.Items.Single()).IsEqualTo(expectedStored);
        }
    }

    /// <summary>Predicts the emitted values and final cache value for the generated decisions.</summary>
    /// <param name="sample">The generated conditions.</param>
    /// <param name="previous">The value present if the cache is seeded.</param>
    /// <param name="fetched">The value returned by a successful fetch.</param>
    /// <param name="shouldFetch">Whether the model expects a fetch.</param>
    /// <returns>The expected output and stored value.</returns>
    private static (List<string?> Output, string? Stored) ModelRefresh(
        (int Seed, bool Cached, bool Fetch, bool Validate, bool Fail, bool Invalidate) sample,
        string previous,
        string fetched,
        bool shouldFetch)
    {
        var stored = sample.Cached ? previous : null;
        List<string?> output = sample.Cached ? [previous] : [];
        if (!shouldFetch)
        {
            return (output, stored);
        }

        if (sample.Fail)
        {
            return (output, sample.Invalidate ? null : stored);
        }

        var accepted = sample.Validate ? fetched : null;
        output.Add(accepted);
        return (output, accepted ?? stored);
    }

    /// <summary>Supplies malformed keys on the untyped path and a synchronous failure on the typed path.</summary>
    /// <param name="keys">Keys to emit.</param>
    private sealed class PropertyKeyCache(string[] keys) : InMemoryBlobCacheBase(ImmediateSequencer.Instance, new SystemJsonSerializer()), IBlobCache
    {
        /// <inheritdoc/>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        IObservable<string> IBlobCache.GetAllKeys() => keys.ToObservable();

        /// <inheritdoc/>
        IObservable<string> IBlobCache.GetAllKeys(Type type) => throw new InvalidOperationException("key enumeration failed");
    }
}
