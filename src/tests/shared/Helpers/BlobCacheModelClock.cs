// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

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

    /// <summary>Creates an immediate scheduler that reads this clock.</summary>
    /// <returns>The test scheduler.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#if REACTIVE_SHIM
    internal ClockScheduler CreateSequencer() => new(this);

    /// <summary>Adapts the test clock to the System.Reactive scheduler contract.</summary>
    /// <param name="clock">The test clock.</param>
    internal sealed class ClockScheduler(BlobCacheModelClock clock) : ISequencer
    {
        /// <inheritdoc/>
        public DateTimeOffset Now => clock.Now;

        /// <inheritdoc/>
        public IDisposable Schedule<TState>(TState state, Func<ISequencer, TState, IDisposable> action) => action(this, state);

        /// <inheritdoc/>
        public IDisposable Schedule<TState>(TState state, TimeSpan dueTime, Func<ISequencer, TState, IDisposable> action) =>
            dueTime <= TimeSpan.Zero ? Schedule(state, action) : throw new NotSupportedException();

        /// <inheritdoc/>
        public IDisposable Schedule<TState>(TState state, DateTimeOffset dueTime, Func<ISequencer, TState, IDisposable> action) =>
            Schedule(state, dueTime - Now, action);
    }
#else
    internal ImmediateSequencer CreateSequencer() => new(this);
#endif
}
