// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests.Helpers;
#else
namespace Akavache.Tests.Helpers;
#endif

/// <summary>Runs generated <see cref="CacheCommand"/> values against an <see cref="IBlobCache"/> and writes the transcript line the <see cref="BlobCacheModel"/> expects.</summary>
internal static class BlobCacheCommandRunner
{
    /// <summary>Executes one command against the cache and returns its transcript line.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="clock">The clock used to resolve expiry and to advance time.</param>
    /// <param name="command">The command.</param>
    /// <returns>The transcript line.</returns>
    internal static Task<string> RunAsync(IBlobCache cache, BlobCacheModelClock clock, CacheCommand command) =>
        command.Kind switch
        {
            CacheCommandKind.Insert or CacheCommandKind.InsertBulk => WriteAsync(InsertOverload(cache, clock, command)),
            CacheCommandKind.GetOne or CacheCommandKind.GetMany or CacheCommandKind.GetAll or CacheCommandKind.GetAllKeys => ReadAsync(cache, command),
            CacheCommandKind.Invalidate => WriteAsync(InvalidateOverload(cache, command)),
            CacheCommandKind.InvalidateAll => WriteAsync(command.Typed ? cache.InvalidateAll(CacheCommand.TypeFor(command.TypeIndex)) : cache.InvalidateAll()),
            CacheCommandKind.UpdateExpiration => WriteAsync(UpdateOverload(cache, clock, command)),
            CacheCommandKind.Vacuum => WriteAsync(cache.Vacuum()),
            _ => AdvanceAsync(clock, command),
        };

    /// <summary>Moves the clock and returns the transcript line.</summary>
    /// <param name="clock">The clock.</param>
    /// <param name="command">The advance command.</param>
    /// <returns>The line.</returns>
    private static Task<string> AdvanceAsync(BlobCacheModelClock clock, CacheCommand command)
    {
        clock.Advance(TimeSpan.FromSeconds(command.AdvanceSeconds));
        return Task.FromResult("ok");
    }

    /// <summary>Picks the Insert overload the command describes.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="command">The command.</param>
    /// <returns>The observable.</returns>
    private static IObservable<RxVoid> InsertOverload(IBlobCache cache, BlobCacheModelClock clock, CacheCommand command)
    {
        var expiry = command.ExpiryFrom(clock.Now);
        var type = CacheCommand.TypeFor(command.TypeIndex);
        var pairs = command.Keys.Select((key, index) => KeyValuePair.Create(key, command.PayloadFor(index))).ToList();

        return (command.Kind == CacheCommandKind.InsertBulk, command.Typed) switch
        {
            (true, true) => cache.Insert(pairs, type, expiry),
            (true, false) => cache.Insert(pairs, expiry),
            (false, true) => cache.Insert(pairs[0].Key, pairs[0].Value, type, expiry),
            _ => cache.Insert(pairs[0].Key, pairs[0].Value, expiry),
        };
    }

    /// <summary>Picks the Invalidate overload the command describes.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="command">The command.</param>
    /// <returns>The observable.</returns>
    private static IObservable<RxVoid> InvalidateOverload(IBlobCache cache, CacheCommand command)
    {
        var type = CacheCommand.TypeFor(command.TypeIndex);
        var keys = command.Keys;

        return (command.Bulk, command.Typed) switch
        {
            (true, true) => cache.Invalidate(keys, type),
            (true, false) => cache.Invalidate(keys),
            (false, true) => cache.Invalidate(keys[0], type),
            _ => cache.Invalidate(keys[0]),
        };
    }

    /// <summary>Picks the UpdateExpiration overload the command describes.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="command">The command.</param>
    /// <returns>The observable.</returns>
    private static IObservable<RxVoid> UpdateOverload(IBlobCache cache, BlobCacheModelClock clock, CacheCommand command)
    {
        var expiry = command.ExpiryFrom(clock.Now);
        var type = CacheCommand.TypeFor(command.TypeIndex);
        var keys = command.Keys;

        return (command.Bulk, command.Typed) switch
        {
            (true, true) => cache.UpdateExpiration(keys, type, expiry),
            (true, false) => cache.UpdateExpiration(keys, expiry),
            (false, true) => cache.UpdateExpiration(keys[0], type, expiry),
            _ => cache.UpdateExpiration(keys[0], expiry),
        };
    }

    /// <summary>Runs a read command and returns the transcript line.</summary>
    /// <param name="cache">The cache.</param>
    /// <param name="command">The read command.</param>
    /// <returns>The line.</returns>
    private static async Task<string> ReadAsync(IBlobCache cache, CacheCommand command)
    {
        var type = CacheCommand.TypeFor(command.TypeIndex);

        switch (command.Kind)
        {
            case CacheCommandKind.GetOne:
            {
                var one = RecordingObserver<byte[]?>.Attach(command.Typed ? cache.Get(command.Keys[0], type) : cache.Get(command.Keys[0]));
                var error = await one.Completion;
                return error is null ? BlobCacheModel.FormatRows([KeyValuePair.Create(command.Keys[0], one.Items.Single()!)]) : error.GetType().Name;
            }

            case CacheCommandKind.GetMany:
            {
                return await ReadRowsAsync(command.Typed ? cache.Get(command.Keys, type) : cache.Get(command.Keys));
            }

            case CacheCommandKind.GetAll:
            {
                return await ReadRowsAsync(cache.GetAll(type));
            }

            default:
            {
                return BlobCacheModel.FormatKeys(await RecordingObserver<string>.CollectAsync(command.Typed ? cache.GetAllKeys(type) : cache.GetAllKeys()));
            }
        }
    }

    /// <summary>Runs a write and returns the transcript line.</summary>
    /// <param name="write">The write observable.</param>
    /// <returns>The line.</returns>
    private static async Task<string> WriteAsync(IObservable<RxVoid> write)
    {
        var error = await RecordingObserver<RxVoid>.RunAsync(write);
        return error is null ? "ok" : error.GetType().Name;
    }

    /// <summary>Reads key and value rows and returns the transcript line.</summary>
    /// <param name="read">The read observable.</param>
    /// <returns>The line.</returns>
    private static async Task<string> ReadRowsAsync(IObservable<KeyValuePair<string, byte[]>> read) =>
        BlobCacheModel.FormatRows(await RecordingObserver<KeyValuePair<string, byte[]>>.CollectAsync(read));
}
