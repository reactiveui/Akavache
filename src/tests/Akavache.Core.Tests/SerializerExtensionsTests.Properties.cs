// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for fetch and create operations.</summary>
public class SerializerExtensionsTests
{
    /// <summary>A null object round-trips as null without preventing other keys from being read.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task NullObjectShouldRoundTrip() =>
        Gen.Char['a', 'z'].Array[1, 20].SampleAsync(async static chars =>
        {
            var key = new string(chars);
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.InsertObject<string?>(key, null))).IsNull();
            var result = await RecordingObserver<string?>.CollectAsync(cache.GetObject<string?>(key));
            await Assert.That(result.Single()).IsNull();
        });

    /// <summary>Hits never invoke the factory; a successful miss is stored and a failed miss is not.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task FetchAndCreateShouldFollowTheCacheModel() =>
        Gen.Select(Gen.Int, Gen.Bool, Gen.Bool).SampleAsync(async static parts =>
        {
            var (seed, cached, fails) = parts;
            var key = Guid.NewGuid().ToString("N");
            var previous = $"old-{seed}";
            var fetched = $"new-{seed}";
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            if (cached)
            {
                await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.InsertObject(key, previous))).IsNull();
            }

            var calls = 0;
            var error = new InvalidOperationException("fetch failed");
            var observer = RecordingObserver<string?>.Attach(cache.GetOrFetchObject(key, () =>
            {
                calls++;
                return fails ? Signal.Throw<string>(error) : Signal.Return(fetched);
            }));

            var expectedError = !cached && fails ? error : null;
            await Assert.That(await observer.Completion).IsSameReferenceAs(expectedError);
            await Assert.That(calls).IsEqualTo(cached ? 0 : 1);
            var expected = cached ? previous : fetched;
            if (expectedError is null)
            {
                await Assert.That(observer.Items.Single()).IsEqualTo(expected);
            }
            else
            {
                await Assert.That(await RecordingObserver<byte[]?>.RunAsync(cache.Get(key))).IsTypeOf<KeyNotFoundException>();
            }

            var created = await RecordingObserver<string?>.CollectAsync(cache.GetOrCreateObject(key, () => fetched));
            await Assert.That(created.Single()).IsEqualTo(expected);
            var stored = await RecordingObserver<string?>.CollectAsync(cache.GetObject<string>(key));
            await Assert.That(stored.Single()).IsEqualTo(expected);
        });
}
