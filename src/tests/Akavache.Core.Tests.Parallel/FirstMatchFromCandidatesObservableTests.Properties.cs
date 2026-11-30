// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for candidate order and subscription lifetimes.</summary>
public partial class FirstMatchFromCandidatesObservableTests
{
    /// <summary>Largest generated candidate value or list length.</summary>
    private const int MatchSampleBound = 12;

    /// <summary>Candidate whose value fails the match predicate.</summary>
    private const int RejectedValue = -1;

    /// <summary>Both inline and delayed candidates keep their first match and subscribe only once.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task FirstMatchShouldBeTheSameForInlineAndDelayedCandidates() =>
        Gen.Select(Gen.Int[0, MatchSampleBound], Gen.Int[-MatchSampleBound, RejectedValue].Array[0, MatchSampleBound])
            .SampleAsync(async static parts =>
            {
                var (match, misses) = parts;
                var candidates = Enumerable.Range(0, misses.Length + 1).ToList();
                int[] matches = [match, RejectedValue];
                var inline = new FirstMatchFromCandidatesObservable<int, int, int>(
                    candidates,
                    index => index == misses.Length ? matches.ToObservable() : Signal.Return(misses[index]),
                    static value => value,
                    static value => value >= 0,
                    NoMatchFallbackValue);
                using var delayed = new Signal<int>();
                var calls = new int[candidates.Count];
                var pending = new FirstMatchFromCandidatesObservable<int, int, int>(
                    candidates,
                    index =>
                    {
                        calls[index]++;
                        return index == misses.Length ? delayed : Signal.Return(misses[index]);
                    },
                    static value => value,
                    static value => value >= 0,
                    NoMatchFallbackValue);

                var actual = new RecordingObserver<int>();
                using var subscription = pending.Subscribe(actual);
                delayed.OnNext(match);
                delayed.OnNext(RejectedValue);
                delayed.OnCompleted();

                await Assert.That(actual.Items.Single()).IsEqualTo(match);
                await Assert.That(actual.TerminalCount).IsEqualTo(1);
                await Assert.That(await actual.Completion).IsNull();
                await Assert.That(Array.TrueForAll(calls, static count => count == 1)).IsTrue();
                await Assert.That((await RecordingObserver<int>.CollectAsync(inline)).Single()).IsEqualTo(match);
            });

    /// <summary>Disposing a pending subscription prevents later values and completion.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task DisposedCandidateShouldNotPublish() =>
        Gen.Int.SampleAsync(async static value =>
        {
            using var pending = new Signal<int>();
            var source = new FirstMatchFromCandidatesObservable<int, int, int>(
                [value],
                _ => pending,
                static candidate => candidate,
                static _ => true,
                NoMatchFallbackValue);
            var observer = new RecordingObserver<int>();
            using (source.Subscribe(observer))
            {
                await Assert.That(observer.TerminalCount).IsEqualTo(0);
            }

            pending.OnNext(value);
            pending.OnCompleted();

            await Assert.That(observer.Items).IsEmpty();
            await Assert.That(observer.TerminalCount).IsEqualTo(0);
        });
}
