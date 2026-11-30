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

/// <summary>Property-based tests for the <see cref="SqliteBlobCache"/> helper methods driven by CsCheck.</summary>
public partial class SqliteBlobCacheHelperTests
{
    /// <summary>Largest number of keys or pairs generated.</summary>
    private const int MaxItems = 10;

    /// <summary>Latest tick count used for generated timestamps, leaving room for offset conversion.</summary>
    private const long MaxTicks = 3_000_000_000_000_000_000L;

    /// <summary>Key materialization keeps order and content for lists, arrays, sets and lazy sequences.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task MaterializeKeysShouldPreserveSequenceForEveryCollectionShape() =>
        Gen.String.AlphaNumeric.List[0, MaxItems]
            .SampleAsync(async static keys =>
            {
                var distinct = keys.Distinct(StringComparer.Ordinal).ToList();

                await Assert.That(SqliteBlobCache.MaterializeKeys(keys).SequenceEqual(keys)).IsTrue();
                await Assert.That(SqliteBlobCache.MaterializeKeys(keys.ToArray()).SequenceEqual(keys)).IsTrue();
                await Assert.That(SqliteBlobCache.MaterializeKeys(keys.Select(static key => key)).SequenceEqual(keys)).IsTrue();

                var set = new HashSet<string>(distinct, StringComparer.Ordinal);
                await Assert.That(SqliteBlobCache.MaterializeKeys(set).SequenceEqual(set)).IsTrue();
            });

    /// <summary>Building entries maps each pair in order with the shared type, creation time and expiry.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task BuildCacheEntriesShouldMapEveryPairInOrder() =>
        Gen.Select(
                Gen.Select(Gen.String.AlphaNumeric, Gen.Byte.Array[0, MaxItems]).List[0, MaxItems],
                Gen.String.AlphaNumeric.Null(),
                Gen.Long[0, MaxTicks],
                Gen.Long[0, MaxTicks],
                Gen.Bool)
            .SampleAsync(async static tuple =>
            {
                var (pairs, typeName, createdTicks, expiryTicks, hasExpiry) = tuple;
                var createdAt = new DateTimeOffset(createdTicks, TimeSpan.Zero);
                DateTimeOffset? expiry = hasExpiry ? new DateTimeOffset(expiryTicks, TimeSpan.Zero) : null;
                var input = pairs.Select(static pair => new KeyValuePair<string, byte[]>(pair.Item1, pair.Item2)).ToList();

                var asCollection = SqliteBlobCache.BuildCacheEntries(input, typeName, createdAt, expiry);
                var asLazy = SqliteBlobCache.BuildCacheEntries(input.Select(static pair => pair), typeName, createdAt, expiry);

                await Assert.That(asCollection.Count).IsEqualTo(input.Count);
                await Assert.That(asLazy.Count).IsEqualTo(input.Count);
                for (var i = 0; i < input.Count; i++)
                {
                    foreach (var entry in new[] { asCollection[i], asLazy[i] })
                    {
                        await Assert.That(entry.Id).IsEqualTo(input[i].Key);
                        await Assert.That(entry.Value).IsSameReferenceAs(input[i].Value);
                        await Assert.That(entry.TypeName).IsEqualTo(typeName);
                        await Assert.That(entry.CreatedAt).IsEqualTo(createdAt);
                        await Assert.That(entry.ExpiresAt).IsEqualTo(expiry);
                    }
                }
            });

    /// <summary>The expiry conversion keeps the instant and keeps null as null.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ToExpiryValueShouldKeepTheUtcInstant() =>
        Gen.Select(Gen.Long[0, MaxTicks], Gen.Int[-14, 14], Gen.Bool)
            .SampleAsync(async static tuple =>
            {
                var (ticks, offsetHours, isNull) = tuple;
                DateTimeOffset? value = isNull ? null : new DateTimeOffset(ticks, TimeSpan.Zero).ToOffset(TimeSpan.FromHours(offsetHours));

                await Assert.That(SqliteBlobCache.ToExpiryValue(value)?.Ticks).IsEqualTo(value?.UtcTicks);
            });
}
