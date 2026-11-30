// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Property-based tests for <see cref="SqliteOperationQueue"/> driven by CsCheck.</summary>
public partial class SqliteOperationQueueTests
{
    /// <summary>Largest number of operations a generated batch holds.</summary>
    private const int MaxOps = 8;

    /// <summary>Largest number of operations a generated queue run holds.</summary>
    private const int MaxQueuedOps = 12;

    /// <summary>Iterations for properties that open a database file per iteration.</summary>
    private const int FileIterations = 25;

    /// <summary>Iterations for properties that share one database file and run one at a time.</summary>
    private const int SharedConnectionIterations = 60;

    /// <summary>Operation kind: a write the worker may batch into a transaction.</summary>
    private const int KindCoalescable = 0;

    /// <summary>Operation kind: a plain operation that always runs outside a batch.</summary>
    private const int KindPlain = 1;

    /// <summary>Operation kind: a row stream operation that always runs outside a batch.</summary>
    private const int KindRowStream = 2;

    /// <summary>Largest operation kind value.</summary>
    private const int MaxKind = 2;

    /// <summary>Batch outcome mode: every op succeeds and the commit runs.</summary>
    private const int ModeAllSucceed = 0;

    /// <summary>Batch outcome mode: one op throws mid batch.</summary>
    private const int ModeOpFails = 1;

    /// <summary>Batch outcome mode: BEGIN throws.</summary>
    private const int ModeBeginThrows = 2;

    /// <summary>Batch outcome mode: COMMIT throws.</summary>
    private const int ModeCommitThrows = 3;

    /// <summary>Number of concurrent shutdown callers.</summary>
    private const int MaxShutdownCallers = 6;

    /// <summary>Upper bound on the wait for a queue to start rejecting work.</summary>
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>A write that throws mid batch must not roll back writes that other ops already reported as successful.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task ExecuteBatchInTransactionShouldPersistEveryOpThatReportedSuccess() =>
        Gen.Select(Gen.Int[1, MaxOps], Gen.Int[-1, MaxOps - 1])
            .SampleAsync(
                async static tuple =>
                {
                    var (count, rawFailIndex) = tuple;
                    var failIndex = rawFailIndex < count ? rawFailIndex : -1;

                    using (Utility.WithEmptyDirectory(out var path))
                    {
                        var conn = SqlitePclRawConnection.Create(Path.Combine(path, $"{Guid.NewGuid():N}.db"), password: null, readOnly: false);
                        try
                        {
                            _ = await RecordingObserver<RxVoid>.RunAsync(conn.CreateSchema());

                            var observers = new RecordingObserver<int>[count];
                            var batch = new List<ISqliteBatchOperation>(count);
                            for (var i = 0; i < count; i++)
                            {
                                var reply = new SqliteReplyObservable<int>();
                                observers[i] = RecordingObserver<int>.Attach(reply);
                                batch.Add(new SqliteOperation<int>(InsertRowBody(i, i == failIndex), reply, coalescable: true));
                            }

                            SqliteOperationQueue.ExecuteBatchInTransaction(conn, batch);

                            var expectedKeys = new List<string>();
                            for (var i = 0; i < count; i++)
                            {
                                var error = await observers[i].Completion;
                                await Assert.That(observers[i].TerminalCount).IsEqualTo(1);
                                if (i == failIndex)
                                {
                                    await Assert.That(error).IsTypeOf<InvalidOperationException>();
                                    continue;
                                }

                                await Assert.That(error).IsNull();
                                await Assert.That(observers[i].Items.Single()).IsEqualTo(i);
                                expectedKeys.Add($"k{i}");
                            }

                            var keys = await RecordingObserver<string>.CollectAsync(conn.GetAllKeys(null, TimeProvider.System.GetUtcNow()));
                            keys.Sort(StringComparer.Ordinal);
                            expectedKeys.Sort(StringComparer.Ordinal);
                            await Assert.That(keys.SequenceEqual(expectedKeys)).IsTrue();
                        }
                        finally
                        {
                            conn.Dispose();
                        }
                    }
                },
                iter: FileIterations);

    /// <summary>With injected transaction delegates every reply ends exactly once and success is only reported when the outcome allows it.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ExecuteBatchInTransactionShouldTerminateEveryReplyExactlyOnce()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var conn = SqlitePclRawConnection.Create(Path.Combine(path, "delegates.db"), password: null, readOnly: false);
            try
            {
                await Gen.Select(Gen.Int[1, MaxOps], Gen.Int[0, MaxOps - 1], Gen.Int[ModeAllSucceed, ModeCommitThrows])
                    .SampleAsync(tuple => AssertBatchOutcomeAsync(conn, tuple.Item1, tuple.Item2 % tuple.Item1, tuple.Item3));
            }
            finally
            {
                conn.Dispose();
            }
        }
    }

    /// <summary>Operations run in exactly the order they were enqueued, whatever mix of batchable and plain ops is queued.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task EnqueueShouldRunOperationsInEnqueueOrder()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var conn = SqlitePclRawConnection.Create(Path.Combine(path, "order.db"), password: null, readOnly: false);
            try
            {
                await Gen.Int[KindCoalescable, MaxKind].List[1, MaxQueuedOps]
                    .SampleAsync(
                        async kinds =>
                        {
                            var log = await RunGatedQueueAsync(conn, kinds);

                            await Assert.That(log.Select(static entry => entry.Index).SequenceEqual(Enumerable.Range(0, kinds.Count))).IsTrue();
                        },
                        iter: SharedConnectionIterations,
                        threads: 1);
            }
            finally
            {
                conn.Dispose();
            }
        }
    }

    /// <summary>No plain or row stream operation ever runs while the connection is inside a coalesced transaction.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CoalescedBatchShouldNeverRunNonCoalescableOpsInsideTransaction()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var conn = SqlitePclRawConnection.Create(Path.Combine(path, "transaction.db"), password: null, readOnly: false);
            try
            {
                await Gen.Int[KindCoalescable, MaxKind].List[1, MaxQueuedOps]
                    .SampleAsync(
                        async kinds =>
                        {
                            var log = await RunGatedQueueAsync(conn, kinds);

                            foreach (var (index, inTransaction) in log)
                            {
                                if (kinds[index] != KindCoalescable)
                                {
                                    await Assert.That(inTransaction).IsFalse();
                                }
                            }
                        },
                        iter: SharedConnectionIterations,
                        threads: 1);
            }
            finally
            {
                conn.Dispose();
            }
        }
    }

    /// <summary>A shutdown posted at any position runs its last will exactly once, ops before it finish and ops after it are rejected.</summary>
    /// <param name="cancellationToken">Cancels the wait for the queue to settle.</param>
    /// <returns>A task.</returns>
    [Test]
    public async Task ShutdownShouldRunLastWillOnceAndSettleEveryQueuedOp(CancellationToken cancellationToken)
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var conn = SqlitePclRawConnection.Create(Path.Combine(path, "shutdown.db"), password: null, readOnly: false);
            try
            {
                await Gen.Select(Gen.Int[KindCoalescable, MaxKind].List[0, MaxQueuedOps], Gen.Int[0, MaxQueuedOps])
                    .SampleAsync(
                        tuple => AssertShutdownScenarioAsync(conn, tuple.Item1, Math.Min(tuple.Item2, tuple.Item1.Count), cancellationToken),
                        iter: FileIterations,
                        threads: 1);
            }
            finally
            {
                conn.Dispose();
            }
        }
    }

    /// <summary>A shutdown that is not posted by hand runs the last will after every queued op has finished.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ShutdownAndWaitShouldFinishQueuedOpsBeforeLastWill()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var conn = SqlitePclRawConnection.Create(Path.Combine(path, "lastwill.db"), password: null, readOnly: false);
            try
            {
                await Gen.Int[KindCoalescable, MaxKind].List[0, MaxQueuedOps]
                    .SampleAsync(
                        async kinds =>
                        {
                            var lastWills = 0;
                            var opsFinishedBeforeLastWill = 0;
                            var queue = new SqliteOperationQueue(conn, "lastwill-property");
                            var observers = new List<RecordingObserver<int>>();
                            for (var i = 0; i < kinds.Count; i++)
                            {
                                observers.Add(EnqueueOfKind(queue, kinds[i], i, log: null));
                            }

                            await Task.Run(() => queue.ShutdownAndWait(_ =>
                            {
                                foreach (var observer in observers)
                                {
                                    if (observer.Completion.IsCompleted)
                                    {
                                        opsFinishedBeforeLastWill++;
                                    }
                                }

                                lastWills++;
                            }));

                            await Assert.That(lastWills).IsEqualTo(1);
                            await Assert.That(opsFinishedBeforeLastWill).IsEqualTo(kinds.Count);
                            foreach (var observer in observers)
                            {
                                await Assert.That(await observer.Completion).IsNull();
                            }
                        },
                        iter: FileIterations,
                        threads: 1);
            }
            finally
            {
                conn.Dispose();
            }
        }
    }

    /// <summary>Concurrent shutdown callers all return and the last will runs once.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ShutdownAndWaitShouldBeIdempotentAcrossConcurrentCallers()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var conn = SqlitePclRawConnection.Create(Path.Combine(path, "concurrent.db"), password: null, readOnly: false);
            try
            {
                await Gen.Int[1, MaxShutdownCallers]
                    .SampleAsync(
                        async callers =>
                        {
                            var lastWills = 0;
                            var queue = new SqliteOperationQueue(conn, "concurrent-property");
                            var tasks = new Task[callers];
                            for (var i = 0; i < callers; i++)
                            {
                                tasks[i] = Task.Run(() => queue.ShutdownAndWait(_ => Interlocked.Increment(ref lastWills)));
                            }

                            await Task.WhenAll(tasks);

                            await Assert.That(Volatile.Read(ref lastWills)).IsEqualTo(1);
                            var rejected = await RecordingObserver<int>.RunAsync(queue.Enqueue(static _ => 0));
                            await Assert.That(rejected).IsTypeOf<ObjectDisposedException>();
                        },
                        iter: FileIterations,
                        threads: 1);
            }
            finally
            {
                conn.Dispose();
            }
        }
    }

    /// <summary>Draining leftovers fails every regular op with ObjectDisposedException and skips shutdown ops, for any inbox content.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DrainLeftoversShouldFailEveryRegularOpAndSkipShutdowns() =>
        Gen.Int[0, MaxKind + 1].List[0, MaxQueuedOps]
            .SampleAsync(async static kinds =>
            {
                using var inbox = new BlockingCollection<ISqliteOperation>();
                var observers = new List<RecordingObserver<int>>();
                var shutdownRuns = 0;
                foreach (var kind in kinds)
                {
                    if (kind == MaxKind + 1)
                    {
                        inbox.Add(new SqliteShutdownOperation(_ => shutdownRuns++));
                        continue;
                    }

                    var reply = new SqliteReplyObservable<int>();
                    observers.Add(RecordingObserver<int>.Attach(reply));
                    inbox.Add(new SqliteOperation<int>(static _ => 0, reply, coalescable: kind == KindCoalescable));
                }

                inbox.CompleteAdding();
                SqliteOperationQueue.DrainLeftovers(inbox);

                foreach (var observer in observers)
                {
                    await Assert.That(await observer.Completion).IsTypeOf<ObjectDisposedException>();
                    await Assert.That(observer.TerminalCount).IsEqualTo(1);
                }

                await Assert.That(shutdownRuns).IsEqualTo(0);
                await Assert.That(inbox.Count).IsEqualTo(0);
            });

    /// <summary>Operations that do not stage results still run exactly once in a successful batch.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ExecuteBatchInTransactionShouldRunUnstagedOperationsExactlyOnce()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var conn = SqlitePclRawConnection.Create(Path.Combine(path, "unstaged.db"), password: null, readOnly: false);
            try
            {
                await Gen.Int[1, MaxOps].SampleAsync(async count =>
                {
                    var operations = Enumerable.Range(0, count).Select(static _ => new CountingOperation()).ToList();

                    SqliteOperationQueue.ExecuteBatchInTransaction(conn, [.. operations], static () => { }, static () => { }, static () => { });

                    foreach (var operation in operations)
                    {
                        await Assert.That(operation.Runs).IsEqualTo(1);
                    }
                });
            }
            finally
            {
                conn.Dispose();
            }
        }
    }

    /// <summary>Runs one batch through the injected-delegate overload and checks every reply ended once with an outcome the mode allows.</summary>
    /// <param name="conn">The connection used only for replays.</param>
    /// <param name="count">The batch size.</param>
    /// <param name="failIndex">The op that throws in <see cref="ModeOpFails"/>.</param>
    /// <param name="mode">The outcome mode.</param>
    /// <returns>A task.</returns>
    private static async Task AssertBatchOutcomeAsync(SqlitePclRawConnection conn, int count, int failIndex, int mode)
    {
        var commits = 0;
        var rollbacks = 0;

        var observers = new RecordingObserver<int>[count];
        var batch = new List<ISqliteBatchOperation>(count);
        for (var i = 0; i < count; i++)
        {
            var reply = new SqliteReplyObservable<int>();
            observers[i] = RecordingObserver<int>.Attach(reply);
            batch.Add(new SqliteOperation<int>(MakeBody(i, mode == ModeOpFails && i == failIndex), reply, coalescable: true));
        }

        SqliteOperationQueue.ExecuteBatchInTransaction(
            conn,
            batch,
            () =>
            {
                if (mode == ModeBeginThrows)
                {
                    throw new InvalidOperationException("begin");
                }
            },
            () =>
            {
                commits++;
                if (mode == ModeCommitThrows)
                {
                    throw new InvalidOperationException("commit");
                }
            },
            () => rollbacks++);

        for (var i = 0; i < count; i++)
        {
            var error = await observers[i].Completion;
            await Assert.That(observers[i].TerminalCount).IsEqualTo(1);

            if (mode == ModeAllSucceed || (mode == ModeOpFails && i != failIndex))
            {
                await Assert.That(error).IsNull();
                await Assert.That(observers[i].Items.Single()).IsEqualTo(i);
            }
            else
            {
                await Assert.That(error).IsNotNull();
                await Assert.That(observers[i].Items.Count).IsEqualTo(0);
            }
        }

        // Replayed ops report success without a commit, so only the full-batch modes commit.
        await Assert.That(commits).IsEqualTo(mode is ModeAllSucceed or ModeCommitThrows ? 1 : 0);
        await Assert.That(rollbacks > 0).IsEqualTo(mode != ModeAllSucceed);
    }

    /// <summary>Queues the kinds behind a gate with a hand-posted shutdown at <paramref name="shutdownPosition"/>, then shuts down and checks every op settled.</summary>
    /// <param name="conn">The connection the queue owns.</param>
    /// <param name="kinds">The operation kinds, in enqueue order.</param>
    /// <param name="shutdownPosition">How many ops precede the hand-posted shutdown.</param>
    /// <param name="cancellationToken">Cancels the wait for the queue to settle.</param>
    /// <returns>A task.</returns>
    private static async Task AssertShutdownScenarioAsync(
        SqlitePclRawConnection conn,
        List<int> kinds,
        int shutdownPosition,
        CancellationToken cancellationToken)
    {
        var postedLastWills = 0;
        var shutdownLastWills = 0;

        var queue = new SqliteOperationQueue(conn, "shutdown-property");
        using var gate = new ManualResetEventSlim(initialState: false);
        var gateObserver = RecordingObserver<int>.Attach(queue.Enqueue(
            _ =>
            {
                gate.Wait(cancellationToken);
                return 0;
            }));

        var observers = new List<RecordingObserver<int>>();
        for (var i = 0; i <= kinds.Count; i++)
        {
            if (i == shutdownPosition)
            {
                _ = queue.TryAddToInbox(new SqliteShutdownOperation(_ => Interlocked.Increment(ref postedLastWills)));
            }

            if (i < kinds.Count)
            {
                observers.Add(EnqueueOfKind(queue, kinds[i], i, log: null));
            }
        }

        // Shutdown must run even if the test is cancelled.
        var shutdown = Task.Run(() => queue.ShutdownAndWait(_ => Interlocked.Increment(ref shutdownLastWills)), CancellationToken.None);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(WaitLimit);
        try
        {
            await ProbeUntilRejectingAsync(queue, observers, timeout.Token);
        }
        finally
        {
            gate.Set();
            await shutdown;
        }

        await Assert.That(await gateObserver.Completion.WaitAsync(timeout.Token)).IsNull();
        await Assert.That(Volatile.Read(ref postedLastWills)).IsEqualTo(1);
        await Assert.That(Volatile.Read(ref shutdownLastWills)).IsEqualTo(0);

        for (var i = 0; i < observers.Count; i++)
        {
            var error = await observers[i].Completion.WaitAsync(timeout.Token);
            await Assert.That(observers[i].TerminalCount).IsEqualTo(1);
            if (i < shutdownPosition)
            {
                await Assert.That(error).IsNull();
            }
            else
            {
                await Assert.That(error).IsTypeOf<ObjectDisposedException>();
            }
        }
    }

    /// <summary>Creates a body that inserts a row inside the ambient or an owned transaction and optionally throws after the write.</summary>
    /// <param name="index">The row index and the result.</param>
    /// <param name="fail">Whether the body throws after writing.</param>
    /// <returns>The body.</returns>
    private static Func<SqlitePclRawConnection, int> InsertRowBody(int index, bool fail) =>
        conn =>
        {
            SqlitePclRawConnection.RunInOwnedTransaction(conn, () =>
            {
                conn.ExecuteNonQuery($"INSERT INTO \"CacheEntry\" (\"Id\", \"CreatedAt\") VALUES ('k{index}', 0)");
                if (fail)
                {
                    throw new InvalidOperationException("op failed after its write");
                }
            });
            return index;
        };

    /// <summary>Creates a body that returns its index and throws when asked to.</summary>
    /// <param name="index">The result.</param>
    /// <param name="fail">Whether the body throws.</param>
    /// <returns>The body.</returns>
    private static Func<SqlitePclRawConnection, int> MakeBody(int index, bool fail) =>
        _ => fail ? throw new InvalidOperationException("op failed") : index;

    /// <summary>Enqueues one operation of the given kind that records its index and transaction state.</summary>
    /// <param name="queue">The queue.</param>
    /// <param name="kind">The operation kind.</param>
    /// <param name="index">The enqueue index.</param>
    /// <param name="log">The log the body appends to, or <see langword="null"/>.</param>
    /// <returns>The observer attached to the reply.</returns>
    private static RecordingObserver<int> EnqueueOfKind(
        SqliteOperationQueue queue,
        int kind,
        int index,
        ConcurrentQueue<(int Index, bool InTransaction)>? log)
    {
        var source = kind == KindRowStream
            ? queue.EnqueueRowStream<int>((conn, emit, _) =>
            {
                log?.Enqueue((index, conn.InTransaction));
                emit(index);
            })
            : queue.Enqueue(
                conn =>
                {
                    log?.Enqueue((index, conn.InTransaction));
                    return index;
                },
                coalescable: kind != KindPlain);

        return RecordingObserver<int>.Attach(source);
    }

    /// <summary>
    /// Runs the kinds through a fresh queue whose worker is held on a gate until everything is queued,
    /// so the worker sees the whole mix at once, then returns the order and transaction state each op saw.
    /// </summary>
    /// <param name="conn">The connection the queue owns.</param>
    /// <param name="kinds">The operation kinds, in enqueue order.</param>
    /// <returns>The run log.</returns>
    private static async Task<List<(int Index, bool InTransaction)>> RunGatedQueueAsync(SqlitePclRawConnection conn, List<int> kinds)
    {
        var queue = new SqliteOperationQueue(conn, "gated-property");
        try
        {
            using var gate = new ManualResetEventSlim(initialState: false);
            var log = new ConcurrentQueue<(int Index, bool InTransaction)>();
            var gateObserver = RecordingObserver<int>.Attach(queue.Enqueue(
                _ =>
                {
                    gate.Wait();
                    return -1;
                }));

            var observers = new List<RecordingObserver<int>>();
            for (var i = 0; i < kinds.Count; i++)
            {
                observers.Add(EnqueueOfKind(queue, kinds[i], i, log));
            }

            gate.Set();
            await Assert.That(await gateObserver.Completion).IsNull();
            foreach (var observer in observers)
            {
                await Assert.That(await observer.Completion).IsNull();
            }

            return [.. log];
        }
        finally
        {
            await Task.Run(() => queue.ShutdownAndWait(static _ => { }));
        }
    }

    /// <summary>Posts scalar and row operations until both are rejected without waiting for the worker.</summary>
    /// <param name="queue">The queue being shut down.</param>
    /// <param name="observers">Receives every probe, including any accepted during shutdown.</param>
    /// <param name="cancellationToken">Bounds the wait for rejection.</param>
    /// <returns>A task that completes when both probes are rejected.</returns>
    private static async Task ProbeUntilRejectingAsync(SqliteOperationQueue queue, List<RecordingObserver<int>> observers, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(1));
        do
        {
            var reply = RecordingObserver<int>.Attach(queue.Enqueue(static _ => 0));
            var rows = RecordingObserver<int>.Attach(queue.EnqueueRowStream<int>(static (_, emit, _) => emit(0)));
            observers.Add(reply);
            observers.Add(rows);
            if (reply.Completion.IsCompleted && rows.Completion.IsCompleted)
            {
                return;
            }
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    /// <summary>Counts executions without publishing a result.</summary>
    private sealed class CountingOperation : ISqliteBatchOperation
    {
        /// <summary>Gets the number of times the operation ran.</summary>
        public int Runs { get; private set; }

        /// <inheritdoc/>
        public bool IsCoalescable => true;

        /// <inheritdoc/>
        public void Execute(SqlitePclRawConnection connection) => Runs++;

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ExecuteStaged(SqlitePclRawConnection connection) => Execute(connection);

        /// <inheritdoc/>
        public void PublishStaged()
        {
        }

        /// <inheritdoc/>
        public void Fail(Exception error)
        {
            // Never failed in this test; nothing waits on a reply.
        }
    }
}
