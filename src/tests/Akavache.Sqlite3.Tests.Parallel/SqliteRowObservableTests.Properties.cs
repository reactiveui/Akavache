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

/// <summary>Property-based tests for <see cref="SqliteRowObservable{T}"/> driven by CsCheck.</summary>
public partial class SqliteRowObservableTests
{
    /// <summary>Largest number of rows a generated producer script emits.</summary>
    private const int MaxRows = 8;

    /// <summary>Largest number of rows the threaded producer emits.</summary>
    private const int MaxThreadedRows = 300;

    /// <summary>Divisor that picks the midpoint of the threaded producer's rows.</summary>
    private const int HalfDivisor = 2;

    /// <summary>A subscriber gets every row in order and the same terminal kind, wherever it attaches relative to the producer.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task RowsShouldReachSubscriberInOrderWithTheProducersTerminal() =>
        Gen.Select(Gen.Int[0, MaxRows], Gen.Bool, Gen.Int[0, MaxRows + 1])
            .SampleAsync(async static tuple =>
            {
                var (rowCount, fails, rawSubscribePoint) = tuple;
                var subscribePoint = Math.Min(rawSubscribePoint, rowCount + 1);
                var stream = new SqliteRowObservable<int>();
                var observer = new RecordingObserver<int>();
                var failure = new InvalidOperationException("producer failed");

                for (var i = 0; i <= rowCount + 1; i++)
                {
                    if (i == subscribePoint)
                    {
                        _ = stream.Subscribe(observer);
                    }

                    if (i < rowCount)
                    {
                        stream.OnNext(i);
                    }
                    else if (i == rowCount && fails)
                    {
                        stream.OnError(failure);
                    }
                    else if (i == rowCount)
                    {
                        stream.OnCompleted();
                    }
                }

                await Assert.That(observer.Items.SequenceEqual(Enumerable.Range(0, rowCount))).IsTrue();
                await Assert.That(observer.TerminalCount).IsEqualTo(1);
                var terminal = await observer.Completion;
                if (fails)
                {
                    await Assert.That(terminal).IsSameReferenceAs(failure);
                }
                else
                {
                    await Assert.That(terminal).IsNull();
                }
            });

    /// <summary>With the producer on another thread while the subscriber attaches, rows stay ordered and completion never overtakes a row.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task RowsShouldStayOrderedWhenSubscribingDuringProduction() =>
        Gen.Int[0, MaxThreadedRows]
            .SampleAsync(async static rowCount =>
            {
                var stream = new SqliteRowObservable<int>();
                var observer = new RecordingObserver<int>();
                using var started = new ManualResetEventSlim(initialState: false);

                var producer = Task.Run(() =>
                {
                    for (var i = 0; i < rowCount; i++)
                    {
                        stream.OnNext(i);
                        if (i == rowCount / HalfDivisor)
                        {
                            started.Set();
                        }
                    }

                    started.Set();
                    stream.OnCompleted();
                });

                started.Wait();
                _ = stream.Subscribe(observer);
                await producer;

                await Assert.That(await observer.Completion).IsNull();
                await Assert.That(observer.Items.SequenceEqual(Enumerable.Range(0, rowCount))).IsTrue();
            });

    /// <summary>After the subscription is disposed the stream reports cancelled and drops later rows and terminals.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DisposedSubscriptionShouldDropLaterRows() =>
        Gen.Select(Gen.Int[0, MaxRows], Gen.Int[0, MaxRows])
            .SampleAsync(async static tuple =>
            {
                var (before, after) = tuple;
                var stream = new SqliteRowObservable<int>();
                var observer = new RecordingObserver<int>();
                var subscription = stream.Subscribe(observer);

                for (var i = 0; i < before; i++)
                {
                    stream.OnNext(i);
                }

                await Assert.That(stream.IsCancelled).IsFalse();
                subscription.Dispose();
                await Assert.That(stream.IsCancelled).IsTrue();

                for (var i = 0; i < after; i++)
                {
                    stream.OnNext(-1);
                }

                stream.OnCompleted();

                await Assert.That(observer.Items.SequenceEqual(Enumerable.Range(0, before))).IsTrue();
                await Assert.That(observer.TerminalCount).IsEqualTo(0);
            });

    /// <summary>A body that throws gives one error, a failed operation gives its error, and a body that emits k rows gives k rows then completion.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task RowStreamOperationShouldReportBodyOutcomeExactlyOnce()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var conn = SqlitePclRawConnection.Create(Path.Combine(path, "rowstream.db"), password: null, readOnly: false);
            try
            {
                await Gen.Select(Gen.Int[0, MaxRows], Gen.Bool)
                    .SampleAsync(async tuple =>
                    {
                        var (rowCount, throws) = tuple;
                        var failure = new InvalidOperationException("scan failed");

                        var stream = new SqliteRowObservable<int>();
                        var observer = RecordingObserver<int>.Attach(stream);
                        new SqliteRowStreamOperation<int>(
                            (_, emit, _) =>
                            {
                                for (var i = 0; i < rowCount; i++)
                                {
                                    emit(i);
                                }

                                if (throws)
                                {
                                    throw failure;
                                }
                            },
                            stream).Execute(conn);

                        await Assert.That(observer.Items.SequenceEqual(Enumerable.Range(0, rowCount))).IsTrue();
                        await Assert.That(observer.TerminalCount).IsEqualTo(1);
                        if (throws)
                        {
                            await Assert.That(await observer.Completion).IsSameReferenceAs(failure);
                        }
                        else
                        {
                            await Assert.That(await observer.Completion).IsNull();
                        }

                        var failedStream = new SqliteRowObservable<int>();
                        var failedObserver = RecordingObserver<int>.Attach(failedStream);
                        new SqliteRowStreamOperation<int>(static (_, _, _) => { }, failedStream).Fail(failure);

                        await Assert.That(failedObserver.TerminalCount).IsEqualTo(1);
                        await Assert.That(await failedObserver.Completion).IsSameReferenceAs(failure);
                    });
            }
            finally
            {
                conn.Dispose();
            }
        }
    }
}
