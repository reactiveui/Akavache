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

/// <summary>Property-based tests for <see cref="SqliteReplyObservable{T}"/> driven by CsCheck.</summary>
public partial class SqliteReplyObservableTests
{
    /// <summary>Script step: subscribe the observer.</summary>
    private const int StepSubscribe = 0;

    /// <summary>Script step: post a result.</summary>
    private const int StepSetResult = 1;

    /// <summary>Script step: post an error.</summary>
    private const int StepSetError = 2;

    /// <summary>Largest number of script steps.</summary>
    private const int MaxSteps = 8;

    /// <summary>Largest result value.</summary>
    private const int MaxValue = 99;

    /// <summary>For any interleaving of subscribe, result and error, the subscriber sees only the first transition, once.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ReplyShouldDeliverOnlyTheFirstTransitionExactlyOnce() =>
        Gen.Select(Gen.Int[StepSubscribe, StepSetError], Gen.Int[0, MaxValue]).List[1, MaxSteps]
            .SampleAsync(async static script =>
            {
                var reply = new SqliteReplyObservable<int>();
                var observer = new RecordingObserver<int>();
                var subscribed = false;
                int? firstValue = null;
                Exception? firstError = null;

                foreach (var (step, value) in script)
                {
                    switch (step)
                    {
                        case StepSubscribe when subscribed:
                        {
                            await Assert.That(() => reply.Subscribe(observer)).Throws<InvalidOperationException>();
                            break;
                        }

                        case StepSubscribe:
                        {
                            _ = reply.Subscribe(observer);
                            subscribed = true;
                            break;
                        }

                        case StepSetResult:
                        {
                            reply.SetResult(value);
                            firstValue ??= firstError is null ? value : null;
                            break;
                        }

                        default:
                        {
                            var error = new InvalidOperationException($"e{value}");
                            reply.SetError(error);
                            firstError ??= firstValue is null ? error : null;
                            break;
                        }
                    }
                }

                await Assert.That(observer.TerminalCount).IsEqualTo(subscribed && (firstValue.HasValue || firstError is not null) ? 1 : 0);
                if (!subscribed)
                {
                    await Assert.That(observer.Items.Count).IsEqualTo(0);
                    return;
                }

                if (firstValue.HasValue)
                {
                    await Assert.That(observer.Items.Single()).IsEqualTo(firstValue.Value);
                    await Assert.That(await observer.Completion).IsNull();
                }
                else if (firstError is not null)
                {
                    await Assert.That(observer.Items.Count).IsEqualTo(0);
                    await Assert.That(await observer.Completion).IsSameReferenceAs(firstError);
                }
            });
}
