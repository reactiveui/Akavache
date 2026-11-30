// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests.Helpers;
#else
namespace Akavache.Tests.Helpers;
#endif

/// <summary>
/// Reference model of the blob cache contract. It applies the same generated commands as the cache
/// under test and writes a transcript line for each, so the two transcripts can be compared.
/// </summary>
internal sealed class BlobCacheModel
{
    /// <summary>The stored rows by key.</summary>
    private readonly Dictionary<string, Row> _rows = [with(StringComparer.Ordinal)];

    /// <summary>Whether typed single-key reads and invalidation match only entries of that type.</summary>
    private readonly bool _typedKeyOperationsFilterByType;

    /// <summary>Initializes a new instance of the <see cref="BlobCacheModel"/> class.</summary>
    /// <param name="clock">The model's own clock, advanced in step with the cache's clock.</param>
    internal BlobCacheModel(BlobCacheModelClock clock)
        : this(clock, typedKeyOperationsFilterByType: true)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="BlobCacheModel"/> class.</summary>
    /// <param name="clock">The model's own clock, advanced in step with the cache's clock.</param>
    /// <param name="typedKeyOperationsFilterByType">Whether typed key reads and invalidation only match that type, as SQLite does.</param>
    internal BlobCacheModel(BlobCacheModelClock clock, bool typedKeyOperationsFilterByType)
    {
        Clock = clock;
        _typedKeyOperationsFilterByType = typedKeyOperationsFilterByType;
    }

    /// <summary>Gets the model's clock.</summary>
    internal BlobCacheModelClock Clock { get; }

    /// <summary>Maps a generated type index to a type name.</summary>
    /// <param name="typeIndex">The type index.</param>
    /// <returns>The type name, or <see langword="null"/> for the untyped index.</returns>
    internal static string? TypeNameOf(int typeIndex) => typeIndex == 0 ? null : CacheCommand.TypeFor(typeIndex).FullName;

    /// <summary>Formats key and payload rows the way the runner formats a cache result.</summary>
    /// <param name="rows">The key and payload pairs.</param>
    /// <returns>The transcript text.</returns>
    internal static string FormatRows(IEnumerable<KeyValuePair<string, byte[]>> rows)
    {
        var lines = rows.Select(static row => $"{row.Key}={Convert.ToHexString(row.Value)}").Order(StringComparer.Ordinal);
        return $"rows:{string.Join(',', lines)}";
    }

    /// <summary>Formats keys the way the runner formats a key listing.</summary>
    /// <param name="keys">The keys.</param>
    /// <returns>The transcript text.</returns>
    internal static string FormatKeys(IEnumerable<string> keys) => $"keys:{string.Join(',', keys.Order(StringComparer.Ordinal))}";

    /// <summary>Applies a command and returns the transcript line the cache must also produce.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The transcript line.</returns>
    internal string Apply(CacheCommand command) => command.Kind switch
    {
        CacheCommandKind.Insert or CacheCommandKind.InsertBulk => ApplyInsert(command),
        CacheCommandKind.GetOne or CacheCommandKind.GetMany or CacheCommandKind.GetAll or CacheCommandKind.GetAllKeys => ApplyRead(command),
        CacheCommandKind.Invalidate or CacheCommandKind.InvalidateAll or CacheCommandKind.UpdateExpiration => ApplyChange(command),
        CacheCommandKind.Vacuum => ApplyVacuum(),
        _ => ApplyAdvance(command),
    };

    /// <summary>Looks up the creation time of a row that has not been removed.</summary>
    /// <param name="key">The cache key.</param>
    /// <returns>The stored creation time, if any.</returns>
    internal DateTimeOffset? CreatedAt(string key) => _rows.TryGetValue(key, out var row) ? row.Created : null;

    /// <summary>Checks whether the read examines the key.</summary>
    /// <param name="command">The read command.</param>
    /// <param name="key">The candidate key.</param>
    /// <returns>Whether the read examines the row.</returns>
    private static bool ExaminesKey(CacheCommand command, string key) => command.Kind switch
    {
        CacheCommandKind.GetOne => command.Keys[0] == key,
        CacheCommandKind.GetMany => command.Keys.Contains(key),
        _ => true,
    };

    /// <summary>Stores a row for each key the command carries, replacing any existing row.</summary>
    /// <param name="command">The insert command.</param>
    /// <returns>The transcript line.</returns>
    private string ApplyInsert(CacheCommand command)
    {
        var typeName = TypeNameOf(command.TypeIndex);
        var expiry = command.ExpiryFrom(Clock.Now);
        var keys = command.Kind == CacheCommandKind.Insert ? command.Keys.Take(1).ToList() : command.Keys;
        for (var i = 0; i < keys.Count; i++)
        {
            _rows[keys[i]] = new(typeName, command.PayloadFor(i), Clock.Now, expiry);
        }

        return "ok";
    }

    /// <summary>Answers a read command from the rows that have not expired.</summary>
    /// <param name="command">The read command.</param>
    /// <returns>The transcript line.</returns>
    private string ApplyRead(CacheCommand command)
    {
        var typeName = TypeNameOf(command.TypeIndex);
        var byType = command.Typed && (_typedKeyOperationsFilterByType || command.Kind is CacheCommandKind.GetAll or CacheCommandKind.GetAllKeys);
        var candidates = _rows.Where(row => !byType || row.Value.TypeName == typeName).ToList();
        if (!_typedKeyOperationsFilterByType)
        {
            // In-memory reads evict expired rows they examined. SQLite reads only filter them.
            foreach (var row in candidates)
            {
                if (row.Value.Expires <= Clock.Now && ExaminesKey(command, row.Key))
                {
                    _ = _rows.Remove(row.Key);
                }
            }
        }

        var visible = candidates.Where(row => row.Value.Expires is null || row.Value.Expires > Clock.Now);

        switch (command.Kind)
        {
            case CacheCommandKind.GetOne:
            {
                var match = visible.Where(row => row.Key == command.Keys[0]).ToList();
                return match.Count == 0 ? nameof(KeyNotFoundException) : FormatRows(match.Select(static row => KeyValuePair.Create(row.Key, row.Value.Value)));
            }

            case CacheCommandKind.GetMany:
            {
                return FormatRows(visible.Where(row => command.Keys.Contains(row.Key)).Select(static row => KeyValuePair.Create(row.Key, row.Value.Value)));
            }

            case CacheCommandKind.GetAll:
            {
                return FormatRows(visible.Select(static row => KeyValuePair.Create(row.Key, row.Value.Value)));
            }

            default:
            {
                return FormatKeys(visible.Select(static row => row.Key));
            }
        }
    }

    /// <summary>Applies a command that removes rows or changes their expiry.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The transcript line.</returns>
    private string ApplyChange(CacheCommand command)
    {
        var typeName = TypeFilterFor(command);
        var targets = command.Kind == CacheCommandKind.InvalidateAll
            ? [.. _rows.Keys]
            : command.Keys.Take(command.Bulk ? command.Keys.Count : 1).ToList();
        var expiry = command.ExpiryFrom(Clock.Now);

        foreach (var key in targets)
        {
            if (!_rows.TryGetValue(key, out var row) || (typeName is not null && row.TypeName != typeName))
            {
                continue;
            }

            if (command.Kind == CacheCommandKind.UpdateExpiration)
            {
                _rows[key] = row with { Expires = expiry };
            }
            else
            {
                _ = _rows.Remove(key);
            }
        }

        return "ok";
    }

    /// <summary>Returns the type name a removal or expiry change must match, or <see langword="null"/> for any type.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The type filter.</returns>
    private string? TypeFilterFor(CacheCommand command)
    {
        var ignoresType = command.Kind == CacheCommandKind.Invalidate && !_typedKeyOperationsFilterByType;
        return command.Typed && !ignoresType ? TypeNameOf(command.TypeIndex) : null;
    }

    /// <summary>Moves the model's clock forward.</summary>
    /// <param name="command">The advance command.</param>
    /// <returns>The transcript line.</returns>
    private string ApplyAdvance(CacheCommand command)
    {
        Clock.Advance(TimeSpan.FromSeconds(command.AdvanceSeconds));
        return "ok";
    }

    /// <summary>Removes expired rows, including the cutoff for the in-memory cache only.</summary>
    /// <returns>The transcript line.</returns>
    private string ApplyVacuum()
    {
        var expired = _typedKeyOperationsFilterByType
            ? _rows.Where(row => row.Value.Expires < Clock.Now)
            : _rows.Where(row => row.Value.Expires <= Clock.Now);
        var keys = expired.Select(static row => row.Key).ToList();
        foreach (var key in keys)
        {
            _ = _rows.Remove(key);
        }

        return "ok";
    }

    /// <summary>A stored row in the model.</summary>
    /// <param name="TypeName">The type name, or <see langword="null"/> when untyped.</param>
    /// <param name="Value">The payload.</param>
    /// <param name="Created">The creation instant.</param>
    /// <param name="Expires">The absolute expiry, or <see langword="null"/>.</param>
    private sealed record Row(string? TypeName, byte[] Value, DateTimeOffset Created, DateTimeOffset? Expires);
}
