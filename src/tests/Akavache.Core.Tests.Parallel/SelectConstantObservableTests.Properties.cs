// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for the constant projection operator.</summary>
public class SelectConstantObservableTests
{
    /// <summary>Maximum source length.</summary>
    private const int MaxValues = 20;

    /// <summary>Constant projection agrees with Select for values, errors and completion.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task ConstantProjectionShouldBehaveLikeSelect() =>
        Gen.Select(Gen.Int.Array[0, MaxValues], Gen.Int, Gen.Bool).SampleAsync(async static parts =>
        {
            var (values, constant, fail) = parts;
            var error = new InvalidOperationException("source failed");
            using var source = new Signal<int>();
            var projected = RecordingObserver<int>.Attach(new SelectConstantObservable<int, int>(source, constant));
            var expected = RecordingObserver<int>.Attach(source.Select(_ => constant));
            foreach (var value in values)
            {
                source.OnNext(value);
            }

            if (fail)
            {
                source.OnError(error);
            }
            else
            {
                source.OnCompleted();
            }

            await Assert.That(projected.Items.SequenceEqual(expected.Items)).IsTrue();
            await Assert.That(projected.TerminalCount).IsEqualTo(1);
            await Assert.That(await projected.Completion).IsSameReferenceAs(await expected.Completion);
        });
}
