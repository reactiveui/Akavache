// Copyright (c) 2019-2026 ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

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

/// <summary>Shared static helpers for the SQLite-backed blob cache.</summary>
#if ENCRYPTED
public partial class EncryptedSqliteBlobCache
#else
public partial class SqliteBlobCache
#endif
{
    /// <summary>Converts an optional offset to UTC time.</summary>
    /// <param name="absoluteExpiration">The expiration, or null.</param>
    /// <returns>The UTC time, or null.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static DateTime? ToExpiryValue(DateTimeOffset? absoluteExpiration) =>
        absoluteExpiration?.UtcDateTime;

    /// <summary>Reads a value from the legacy V10 <c>CacheElement</c> table.</summary>
    /// <param name="connection">The Akavache SQLite connection.</param>
    /// <param name="key">The cache key.</param>
    /// <param name="now">Current time for expiry checks.</param>
    /// <param name="type">Type filter.</param>
    /// <returns>The raw legacy bytes, or <see langword="null"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<byte[]?> TryGetLegacyValue(IAkavacheConnection connection, string key, DateTimeOffset now, Type? type) =>
        connection.TryReadLegacyV10Value(key, now, type);

    /// <summary>Initializes the database schema.</summary>
    /// <param name="connection">The Akavache SQLite connection.</param>
    /// <param name="gate">The initialization signal.</param>
    /// <param name="scheduler">The scheduler.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void InitializeDatabase(IAkavacheConnection connection, InitSignal gate, ISequencer scheduler) =>
        connection.CreateSchema()
            .SubscribeOn(scheduler)
            .Subscribe(
                onNext: static _ => { },
                onError: gate.Fail,
                onCompleted: gate.Complete);

    /// <summary>Materializes keys into a concrete list.</summary>
    /// <param name="keys">The key sequence.</param>
    /// <returns>An read-only view of the keys.</returns>
    internal static IReadOnlyList<string> MaterializeKeys(IEnumerable<string> keys)
    {
        if (keys is IReadOnlyList<string> alreadyList)
        {
            return alreadyList;
        }

        if (keys is ICollection<string> collection)
        {
            var buffer = new string[collection.Count];
            collection.CopyTo(buffer, 0);
            return buffer;
        }

        return [.. keys];
    }

    /// <summary>Constructs a list of cache entry rows.</summary>
    /// <param name="keyValuePairs">The source key/value pairs.</param>
    /// <param name="typeName">Optional type discriminator.</param>
    /// <param name="createdAt">Creation timestamp.</param>
    /// <param name="expiry">Optional absolute expiration.</param>
    /// <returns>A materialized list of rows.</returns>
    internal static List<CacheEntry> BuildCacheEntries(
        IEnumerable<KeyValuePair<string, byte[]>> keyValuePairs,
        string? typeName,
        DateTimeOffset createdAt,
        DateTimeOffset? expiry)
    {
        var entries = new List<CacheEntry>(
            keyValuePairs is ICollection<KeyValuePair<string, byte[]>> c ? c.Count : DefaultEntryCapacity);
        foreach (var kvp in keyValuePairs)
        {
            entries.Add(new(kvp.Key, typeName, kvp.Value, createdAt, expiry));
        }

        return entries;
    }
}
