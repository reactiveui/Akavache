// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests.Helpers;
#else
namespace Akavache.Tests.Helpers;
#endif

/// <summary>Observer that records what an observable delivers and when it ends, for property tests.</summary>
/// <typeparam name="T">The element type.</typeparam>
public sealed class RecordingObserver<T> : IObserver<T>
{
    /// <summary>Completes with the terminal error, or <see langword="null"/> on normal completion.</summary>
    private readonly TaskCompletionSource<Exception?> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Guards <see cref="Items"/> against a producer and a replaying subscriber on different threads.</summary>
    private readonly Lock _gate = new();

    /// <summary>Count of terminal notifications received.</summary>
    private int _terminalCount;

    /// <summary>Gets the values received.</summary>
    public List<T> Items { get; } = [];

    /// <summary>Gets a task that completes with the terminal error, or <see langword="null"/> on normal completion.</summary>
    public Task<Exception?> Completion => _done.Task;

    /// <summary>Gets the number of terminal notifications received.</summary>
    public int TerminalCount => Volatile.Read(ref _terminalCount);

    /// <summary>Subscribes a new recording observer to the source.</summary>
    /// <param name="source">The source to record.</param>
    /// <returns>The observer.</returns>
    public static RecordingObserver<T> Attach(IObservable<T> source)
    {
        var observer = new RecordingObserver<T>();
        _ = source.Subscribe(observer);
        return observer;
    }

    /// <summary>Records the source and waits for it to end.</summary>
    /// <param name="source">The source to run.</param>
    /// <returns>The terminal error, or <see langword="null"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Task<Exception?> RunAsync(IObservable<T> source) => Attach(source).Completion;

    /// <summary>Collects every value from a source, failing if the source errors.</summary>
    /// <param name="source">The source to collect.</param>
    /// <returns>The values.</returns>
    public static async Task<List<T>> CollectAsync(IObservable<T> source)
    {
        var observer = Attach(source);
        var error = await observer.Completion;
        return error is null ? observer.Items : throw error;
    }

    /// <inheritdoc/>
    public void OnNext(T value)
    {
        lock (_gate)
        {
            Items.Add(value);
        }
    }

    /// <inheritdoc/>
    public void OnError(Exception error)
    {
        _ = Interlocked.Increment(ref _terminalCount);
        _ = _done.TrySetResult(error);
    }

    /// <inheritdoc/>
    public void OnCompleted()
    {
        _ = Interlocked.Increment(ref _terminalCount);
        _ = _done.TrySetResult(null);
    }
}
