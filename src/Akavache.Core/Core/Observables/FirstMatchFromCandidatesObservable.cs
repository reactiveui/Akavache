// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Core.Observables;
#else
namespace Akavache.Core.Observables;
#endif

/// <summary>
/// Visits candidates in order and emits the first transformed value that passes the predicate.
/// A candidate that cannot be projected or ends in an error is skipped. If no value matches,
/// the observable emits the fallback.
/// </summary>
/// <typeparam name="TKey">The candidate type.</typeparam>
/// <typeparam name="TRaw">The value type emitted by a projected candidate.</typeparam>
/// <typeparam name="TResult">The transformed value type.</typeparam>
/// <param name="candidates">The candidates in lookup order.</param>
/// <param name="project">Projects a candidate to its source observable.</param>
/// <param name="transform">Transforms values from the source.</param>
/// <param name="predicate">Decides whether a transformed value matches.</param>
/// <param name="fallback">The value to emit if no candidate matches.</param>
internal sealed class FirstMatchFromCandidatesObservable<TKey, TRaw, TResult>(
    IReadOnlyList<TKey> candidates,
    Func<TKey, IObservable<TRaw>> project,
    Func<TRaw, TResult> transform,
    Func<TResult, bool> predicate,
    TResult fallback) : IObservable<TResult>
{
    /// <inheritdoc/>
    public IDisposable Subscribe(IObserver<TResult> observer)
    {
        ArgumentExceptionHelper.ThrowIfNull(observer);

        if (candidates.Count == 0)
        {
            observer.OnNext(fallback);
            observer.OnCompleted();
            return Scope.Empty;
        }

        var sink = new AsyncSink(observer, candidates, project, transform, predicate, fallback, 0);
        sink.TryNext();
        return sink;
    }

    /// <summary>Tracks the active candidate and advances on either a synchronous or asynchronous terminal notification.</summary>
    /// <param name="downstream">The observer that receives the match or fallback.</param>
    /// <param name="candidates">The candidates in lookup order.</param>
    /// <param name="project">Projects a candidate to its source observable.</param>
    /// <param name="transform">Transforms values from the source.</param>
    /// <param name="predicate">Decides whether a transformed value matches.</param>
    /// <param name="fallback">The value to emit if no candidate matches.</param>
    /// <param name="startIndex">The first candidate to evaluate.</param>
    internal sealed class AsyncSink(
        IObserver<TResult> downstream,
        IReadOnlyList<TKey> candidates,
        Func<TKey, IObservable<TRaw>> project,
        Func<TRaw, TResult> transform,
        Func<TResult, bool> predicate,
        TResult fallback,
        int startIndex) : IObserver<TRaw>, IDisposable
    {
        /// <summary>The current subscription, which may arrive after synchronous completion or disposal.</summary>
        private readonly SwapDisposable _subscription = new();

        /// <summary>Index of the next candidate.</summary>
        private int _index = startIndex;

        /// <summary>Set when a value is published or the observer unsubscribes.</summary>
        private int _done;

        /// <summary>Counts requests to advance that have not finished yet.</summary>
        private int _pendingMoves;

        /// <inheritdoc/>
        public void OnNext(TRaw value)
        {
            if (Volatile.Read(ref _done) != 0)
            {
                return;
            }

            TResult transformed;
            try
            {
                transformed = transform(value);
            }
            catch
            {
                return;
            }

            if (predicate(transformed))
            {
                Finish(transformed);
            }
        }

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnError(Exception error) => TryNext();

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void OnCompleted() => TryNext();

        /// <inheritdoc/>
        public void Dispose()
        {
            Volatile.Write(ref _done, 1);
            _subscription.Dispose();
        }

        /// <summary>Advances to the next candidate without reentering the subscription that is still being installed.</summary>
        internal void TryNext()
        {
            // Inline and delayed completion use the same drain. A terminal notification
            // during Subscribe queues the advance until the returned subscription is installed.
            if (Interlocked.Increment(ref _pendingMoves) != 1)
            {
                return;
            }

            do
            {
                if (Volatile.Read(ref _done) == 0)
                {
                    MoveNext();
                }
            }
            while (Interlocked.Decrement(ref _pendingMoves) != 0);
        }

        /// <summary>Subscribes to the next available candidate.</summary>
        internal void MoveNext()
        {
            _subscription.Disposable = null;
            while (_index < candidates.Count && Volatile.Read(ref _done) == 0)
            {
                var key = candidates[_index];
                _index++;
                IObservable<TRaw> projected;
                try
                {
                    projected = project(key);
                }
                catch
                {
                    continue;
                }

                _subscription.Disposable = projected.Subscribe(this);
                return;
            }

            Finish(fallback);
        }

        /// <summary>Publishes a result once unless cancellation won.</summary>
        /// <param name="result">The value to emit.</param>
        internal void Finish(TResult result)
        {
            if (Interlocked.Exchange(ref _done, 1) != 0)
            {
                return;
            }

            try
            {
                downstream.OnNext(result);
                downstream.OnCompleted();
            }
            finally
            {
                _subscription.Dispose();
            }
        }
    }
}
