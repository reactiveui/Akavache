// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Settings.Tests;
#else
namespace Akavache.Settings.Tests;
#endif

/// <summary>Properties for settings replay and disposal.</summary>
public partial class SettingsValueSubjectTests
{
    /// <summary>Maximum generated number of published values.</summary>
    private const int MaxUpdates = 16;

    /// <summary>Every observer sees the value at subscription followed by updates until it detaches.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task ValueSubjectShouldMatchAReplayModel() =>
        Gen.Select(Gen.Int, Gen.Int.Array[0, MaxUpdates], Gen.Int[0, MaxUpdates]).SampleAsync(async static parts =>
        {
            var (seed, values, after) = parts;
            var subject = new SettingsValueSubject<int>(seed);
            var cancelled = new RecordingObserver<int>();
            var subscription = subject.Subscribe(cancelled);
            var active = RecordingObserver<int>.Attach(subject);
            var count = after % (values.Length + 1);
            foreach (var value in values.Take(count))
            {
                subject.OnNext(value);
            }

            subscription.Dispose();
            foreach (var value in values.Skip(count))
            {
                subject.OnNext(value);
            }

            subject.Dispose();
            subject.OnNext(seed);
            var final = values.Length == 0 ? seed : values[^1];
            var late = RecordingObserver<int>.Attach(subject);

            await Assert.That(subject.Value).IsEqualTo(final);
            await Assert.That(cancelled.Items.SequenceEqual([seed, .. values.Take(count)])).IsTrue();
            await Assert.That(cancelled.TerminalCount).IsEqualTo(0);
            await Assert.That(active.Items.SequenceEqual([seed, .. values])).IsTrue();
            await Assert.That(active.TerminalCount).IsEqualTo(1);
            await Assert.That(late.Items.Single()).IsEqualTo(final);
            await Assert.That(late.TerminalCount).IsEqualTo(1);
        });
}
