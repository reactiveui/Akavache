// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for cache row equality and hash consistency.</summary>
public partial class CacheEntryTests
{
    /// <summary>Maximum random cache payload size.</summary>
    private const int MaxRowBytes = 16;

    /// <summary>Timestamp away from offset conversion limits.</summary>
    private static readonly DateTimeOffset PropertyEpoch = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Content-equivalent rows compare and hash equally, independent of array identity and UTC offset.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task RowsShouldCompareByContentAndInstants() =>
        Gen.Select(Gen.String.AlphaNumeric, Gen.Byte.Array[0, MaxRowBytes], Gen.Int).SampleAsync(async static parts =>
        {
            var (key, value, ticks) = parts;
            var created = PropertyEpoch.AddTicks(ticks);
            var entry = new CacheEntry(key, typeof(int).FullName, value, created, created.AddDays(1));
            var copy = entry with { Value = [.. value], CreatedAt = created.ToOffset(TimeSpan.FromMinutes(1)) };

            await Assert.That(entry.Equals(copy) && copy.Equals(entry)).IsTrue();
            await Assert.That(entry.GetHashCode()).IsEqualTo(copy.GetHashCode());
            await Assert.That(entry == entry with { Id = $"{key}x" }).IsFalse();
            await Assert.That(entry == entry with { TypeName = typeof(string).FullName }).IsFalse();
            await Assert.That(entry == entry with { CreatedAt = created.AddTicks(1) }).IsFalse();
            await Assert.That(entry == entry with { ExpiresAt = null }).IsFalse();
            await Assert.That(entry == entry with { Value = null }).IsFalse();
        });
}
