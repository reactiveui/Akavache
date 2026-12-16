// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Tests for the JSON metadata cache extensions.</summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
public class JsonBlobCacheExtensionsTests
{
    /// <summary>A null byte payload from a cache is reported as a missing key.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task GetObjectShouldRejectNullPayload()
    {
        using NullPayloadCache cache = new();
        await Assert.That(async () => await ((IBlobCache)cache).GetObject("missing", SerializerTestContext.Default.String).FirstAsync())
            .Throws<KeyNotFoundException>();
    }

    /// <summary>Reads every stored value using the supplied JSON metadata.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task GetAllObjectsShouldDeserializeStoredValues()
    {
        using InMemoryBlobCache cache = new(ImmediateSequencer.Instance, new SystemJsonSerializer());
        var metadata = SerializerTestContext.Default.String;
        _ = await cache.InsertObjects(metadata, [new KeyValuePair<string, string>("first", "one"), new KeyValuePair<string, string>("second", "two")]).FirstAsync();

        var values = await cache.GetAllObjects(metadata).ToArray();

        const int expectedCount = 2;
        await Assert.That(values.Length).IsEqualTo(expectedCount);
        await Assert.That(values).Contains("one");
        await Assert.That(values).Contains("two");
    }

    /// <summary>Rejects a missing factory before reading the cache.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task GetOrCreateObjectShouldRejectNullFactory()
    {
        using InMemoryBlobCache cache = new(ImmediateSequencer.Instance, new SystemJsonSerializer());
        await Assert.That(() => cache.GetOrCreateObject("key", (Func<string>)null!, SerializerTestContext.Default.String))
            .Throws<ArgumentNullException>();
    }

    /// <summary>A missing value is created once, stored, and returned on the next lookup.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task GetOrCreateObjectShouldStoreCreatedValue()
    {
        using InMemoryBlobCache cache = new(ImmediateSequencer.Instance, new SystemJsonSerializer());
        var metadata = SerializerTestContext.Default.String;
        var calls = 0;
        const string createdValue = "created";

        var created = await cache.GetOrCreateObject(
            "key",
            () =>
            {
                calls++;
                return createdValue;
            },
            metadata).FirstAsync();
        var cached = await cache.GetOrCreateObject(
            "key",
            () =>
            {
                calls++;
                return "replacement";
            },
            metadata).FirstAsync();

        await Assert.That(created).IsEqualTo(createdValue);
        await Assert.That(cached).IsEqualTo(createdValue);
        await Assert.That(calls).IsEqualTo(1);
    }

    /// <summary>Null values are stored as empty data and omitted from bulk reads.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task NullObjectShouldBeOmittedFromBulkReads()
    {
        using InMemoryBlobCache cache = new(ImmediateSequencer.Instance, new SystemJsonSerializer());
        var metadata = SerializerTestContext.Default.String;
        const string valueKey = "value";

        _ = await cache.InsertObject("null", (string)null!, null, metadata).FirstAsync();
        _ = await cache.InsertObject(metadata, valueKey, "present").FirstAsync();
        var single = await cache.GetObject("null", metadata).FirstAsync();
        var values = await cache.GetObjects(["null", valueKey], metadata).ToArray();

        await Assert.That(single).IsNull();
        await Assert.That(values.Length).IsEqualTo(1);
        await Assert.That(values[0].Key).IsEqualTo(valueKey);
        await Assert.That(values[0].Value).IsEqualTo("present");
    }

    /// <summary>A cache that emits a null payload for typed reads.</summary>
    private sealed class NullPayloadCache : InMemoryBlobCacheBase, IBlobCache
    {
        /// <summary>Initializes a new instance of the <see cref="NullPayloadCache"/> class.</summary>
        public NullPayloadCache()
            : base(ImmediateSequencer.Instance, new SystemJsonSerializer())
        {
        }

        /// <inheritdoc />
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        IObservable<byte[]?> IBlobCache.Get(string key, Type type) => Signal.Return<byte[]?>(null);
    }
}
