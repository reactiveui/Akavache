// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if ENCRYPTED
#if REACTIVE_SHIM
namespace Akavache.Reactive.EncryptedSqlite3;
#else
namespace Akavache.EncryptedSqlite3;
#endif
#else
#if REACTIVE_SHIM
namespace Akavache.Reactive.Sqlite3;
#else
namespace Akavache.Sqlite3;
#endif
#endif

/// <summary>
/// Non-generic inbox interface used by <see cref="SqliteOperationQueue"/> to hold
/// heterogeneous operations in one collection. Each operation knows how to run itself
/// against the owning connection (on the worker thread) and how to fail itself if the
/// queue shuts down before it got a turn (so waiting subscribers are notified rather
/// than hanging).
/// </summary>
internal interface ISqliteOperation
{
    /// <summary>Gets a value indicating whether this operation can be batched with adjacent writes into a single transaction by the worker loop.</summary>
    bool IsCoalescable { get; }

    /// <summary>Executes the operation body against <paramref name="connection"/> on the worker thread.</summary>
    /// <param name="connection">The owning connection.</param>
    void Execute(SqlitePclRawConnection connection);

    /// <summary>
    /// Runs the operation inside a batch transaction without telling the caller yet. The outcome is
    /// held until <see cref="PublishStaged"/>, so a failed commit cannot contradict a reply that
    /// already reported success. Operations that never join a batch just run normally.
    /// </summary>
    /// <param name="connection">The owning connection.</param>
    void ExecuteStaged(SqlitePclRawConnection connection) => Execute(connection);

    /// <summary>Delivers the outcome held by <see cref="ExecuteStaged"/> once the batch has committed.</summary>
    void PublishStaged()
    {
        // Operations that never join a batch hold nothing staged, so there is nothing to deliver.
    }

    /// <summary>Fails any pending reply observable for this operation — invoked when the queue is torn down before the operation ran.</summary>
    /// <param name="error">The exception to report to the waiting subscriber.</param>
    void Fail(Exception error);
}
