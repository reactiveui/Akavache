// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for dispatch through a pending or completed initialization signal.</summary>
public partial class GatedByInitObservableTests
{
    /// <summary>Largest generated set of subscriptions per sample.</summary>
    private const int MaxSubscriptions = 16;

    /// <summary>Pending subscribers are released once, and the first terminal signal wins.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task GateShouldFollowTheFirstTerminalSignal() =>
        Gen.Select(Gen.Bool.Array[1, MaxSubscriptions], Gen.Bool, Gen.Int).SampleAsync(async static sample =>
        {
            var (cancelled, fail, value) = sample;
            var signal = new InitSignal();
            var error = new InvalidOperationException("initialization failed");
            var calls = 0;
            var gate = signal.Gate(() =>
            {
                calls++;
                return Signal.Return(value);
            });
            var observers = new RecordingObserver<int>[cancelled.Length];
            for (var index = 0; index < cancelled.Length; index++)
            {
                var observer = new RecordingObserver<int>();
                observers[index] = observer;
                var subscription = gate.Subscribe(observer);
                if (cancelled[index])
                {
                    subscription.Dispose();
                }
            }

            await Assert.That(calls).IsEqualTo(0);
            if (fail)
            {
                signal.Fail(error);
                signal.Complete();
            }
            else
            {
                signal.Complete();
                signal.Fail(error);
            }

            var late = RecordingObserver<int>.Attach(gate);
            await Assert.That(late.TerminalCount).IsEqualTo(1);
            await Assert.That(await late.Completion).IsSameReferenceAs(fail ? error : null);
            await Assert.That(late.Items.SequenceEqual(fail ? [] : [value])).IsTrue();
            await Assert.That(calls).IsEqualTo(fail ? 0 : 1 + cancelled.Count(static cancel => !cancel));
            for (var index = 0; index < cancelled.Length; index++)
            {
                var observer = observers[index];
                var active = !cancelled[index];
                await Assert.That(observer.TerminalCount).IsEqualTo(active ? 1 : 0);
                await Assert.That(observer.Items.SequenceEqual(active && !fail ? [value] : [])).IsTrue();
                if (active)
                {
                    await Assert.That(await observer.Completion).IsSameReferenceAs(fail ? error : null);
                }
            }
        });
}
