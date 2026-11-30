// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for request key identity and pending request sharing.</summary>
public partial class RequestCacheTests
{
    /// <summary>Maximum number of listeners or key characters in a generated sample.</summary>
    private const int MaxRequestSample = 12;

    /// <summary>Removing a key clears all its types but does not remove a longer key with that suffix.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task RequestRemovalShouldMatchTheExactKey() =>
        Gen.Char["abc:"].Array[1, MaxRequestSample].SampleAsync(
            AssertExactRemovalAsync,
            threads: 1);

    /// <summary>All pending listeners share one fetch, which is removed after completion.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task PendingRequestsShouldShareOneFetch() =>
        Gen.Select(Gen.Int[2, MaxRequestSample], Gen.Int).SampleAsync(
            AssertSharedFetchAsync,
            threads: 1);

    /// <summary>Checks a pair of distinct keys that share a suffix.</summary>
    /// <param name="letters">The requested key.</param>
    /// <returns>A task.</returns>
    private static async Task AssertExactRemovalAsync(char[] letters)
    {
        RequestCache.Clear();
        try
        {
            var key = new string(letters);
            var other = $"other:{key}";
            _ = RequestCache.GetOrCreateRequest(key, Signal.Never<int>);
            _ = RequestCache.GetOrCreateRequest(key, Signal.Never<string>);
            _ = RequestCache.GetOrCreateRequest(other, Signal.Never<int>);

            RequestCache.RemoveRequestsForKey(key);

            await Assert.That(RequestCache.HasInFlightRequest(key, typeof(int))).IsFalse();
            await Assert.That(RequestCache.HasInFlightRequest(key, typeof(string))).IsFalse();
            await Assert.That(RequestCache.HasInFlightRequest(other, typeof(int))).IsTrue();
        }
        finally
        {
            RequestCache.Clear();
        }
    }

    /// <summary>Subscribes all listeners before publishing the shared value.</summary>
    /// <param name="sample">The listener count and value.</param>
    /// <returns>A task.</returns>
    private static async Task AssertSharedFetchAsync((int Count, int Value) sample)
    {
        RequestCache.Clear();
        var source = new Signal<int>();
        try
        {
            const string key = "shared";
            var calls = 0;
            var observers = new RecordingObserver<int>[sample.Count];
            for (var index = 0; index < observers.Length; index++)
            {
                observers[index] = RecordingObserver<int>.Attach(RequestCache.GetOrCreateRequest(key, () =>
                {
                    calls++;
                    return source;
                }));
            }

            await Assert.That(calls).IsEqualTo(1);
            await Assert.That(RequestCache.HasInFlightRequest(key, typeof(int))).IsTrue();
            source.OnNext(sample.Value);
            source.OnCompleted();
            foreach (var observer in observers)
            {
                await Assert.That(await observer.Completion).IsNull();
                await Assert.That(observer.Items.Single()).IsEqualTo(sample.Value);
            }

            await Assert.That(RequestCache.HasInFlightRequest(key, typeof(int))).IsFalse();
            var next = RequestCache.GetOrCreateRequest(key, () => Signal.Return(sample.Value + 1));
            await Assert.That((await RecordingObserver<int>.CollectAsync(next)).Single()).IsEqualTo(sample.Value + 1);
        }
        finally
        {
            source.Dispose();
            RequestCache.Clear();
        }
    }
}
