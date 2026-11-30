// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Settings.Tests;
#else
namespace Akavache.Settings.Tests;
#endif

/// <summary>Properties for settings cold loads and writes.</summary>
public class SettingsStreamTests
{
    /// <summary>Settings load a stored value once, unless Set already supplied a value.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task ColdLoadShouldRespectAnEarlierSet() =>
        Gen.Select(Gen.Int, Gen.Int, Gen.Bool).SampleAsync(async static parts =>
        {
            const string key = "property";
            var (stored, updated, setFirst) = parts;
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.InsertObject(key, stored))).IsNull();
            using var stream = new SettingsStream<int>(cache, key, 0);
            var observer = RecordingObserver<int>.Attach(stream);

            if (setFirst)
            {
                await Assert.That(await RecordingObserver<RxVoid>.RunAsync(stream.Set(updated))).IsNull();
            }

            var load = stream.EnsureLoaded();
            await Assert.That(stream.EnsureLoaded()).IsSameReferenceAs(load);
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(load)).IsNull();
            await Assert.That(observer.Items.SequenceEqual([0, setFirst ? updated : stored])).IsTrue();
        });
}
