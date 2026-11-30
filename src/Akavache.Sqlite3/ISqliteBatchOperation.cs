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

/// <summary>Represents an operation that can defer its reply until a batch transaction commits.</summary>
internal interface ISqliteBatchOperation : ISqliteOperation
{
    /// <summary>Gets a value indicating whether the worker may batch this operation with adjacent writes.</summary>
    bool IsCoalescable { get; }

    /// <summary>Runs the operation and holds its result until the batch commits.</summary>
    /// <param name="connection">The owning connection.</param>
    void ExecuteStaged(SqlitePclRawConnection connection);

    /// <summary>Delivers the held result once the batch commits.</summary>
    void PublishStaged();
}
