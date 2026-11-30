// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests.Helpers;
#else
namespace Akavache.Tests.Helpers;
#endif

/// <summary>A clock the property tests move by hand, always reporting UTC.</summary>
internal sealed class BlobCacheModelClock : TimeProvider
{
    /// <summary>Initializes a new instance of the <see cref="BlobCacheModelClock"/> class.</summary>
    /// <param name="start">The starting instant.</param>
    public BlobCacheModelClock(DateTimeOffset start) => Now = start;

    /// <inheritdoc/>
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    /// <summary>Gets the current instant.</summary>
    internal DateTimeOffset Now { get; private set; }

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => Now;

    /// <summary>Moves the clock forward.</summary>
    /// <param name="amount">How far to move it.</param>
    internal void Advance(TimeSpan amount) => Now += amount;
}
