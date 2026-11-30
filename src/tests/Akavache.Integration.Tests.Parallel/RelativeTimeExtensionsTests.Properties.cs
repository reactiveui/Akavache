// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for relative cache expiration.</summary>
public class RelativeTimeExtensionsTests
{
    /// <summary>Key whose expiry is set after insertion.</summary>
    private const string UpdatedKey = "updated";

    /// <summary>Reference instant for all generated deadlines.</summary>
    private static readonly DateTimeOffset Epoch = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Relative insertion and update use scheduler time and expire on the exact tick.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task RelativeExpirationShouldUseTheSchedulerClock() =>
        Gen.Int[1, int.MaxValue].SampleAsync(async static ticks =>
        {
            var clock = new BlobCacheModelClock(Epoch);
            using var cache = new InMemoryBlobCache(clock.CreateSequencer(), new SystemJsonSerializer());
            var expiration = TimeSpan.FromTicks(ticks);
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert("bytes", [1], expiration))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.InsertObject("object", ticks, expiration))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert(UpdatedKey, [1]))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.UpdateExpiration(UpdatedKey, expiration))).IsNull();

            clock.Advance(TimeSpan.FromTicks(ticks - 1));
            await Assert.That(await RecordingObserver<string>.CollectAsync(cache.GetAllKeys())).IsEquivalentTo(["bytes", "object", UpdatedKey]);
            clock.Advance(TimeSpan.FromTicks(1));
            await Assert.That(await RecordingObserver<string>.CollectAsync(cache.GetAllKeys())).IsEmpty();
        });
}
