// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Verifies the response reader's stream and cancellation contracts.</summary>
public class HttpResponseBodyStreamTests
{
    /// <summary>URL associated with the test response.</summary>
    private const string ResponseUrl = "https://example.com";

    /// <summary>Only asynchronous forward reads are supported.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task StreamShouldRejectUnsupportedOperations()
    {
        await using MemoryStream source = new([1]);
        await using HttpResponseBodyStream stream = new(source, ResponseUrl, source.Length, CancellationToken.None);
        await Assert.That(stream.CanRead).IsTrue();
        await Assert.That(stream.CanSeek).IsFalse();
        await Assert.That(stream.CanWrite).IsFalse();
        await Assert.That(() => _ = stream.Length).Throws<NotSupportedException>();
        await Assert.That(() => _ = stream.Position).Throws<NotSupportedException>();
        await Assert.That(() => stream.Position = 0).Throws<NotSupportedException>();
        await Assert.That(() => stream.Flush()).Throws<NotSupportedException>();
        await Assert.That(() => stream.Read(new byte[1], 0, 1)).Throws<NotSupportedException>();
        await Assert.That(() => stream.Seek(0, SeekOrigin.Begin)).Throws<NotSupportedException>();
        await Assert.That(() => stream.SetLength(0)).Throws<NotSupportedException>();
        await Assert.That(() => stream.Write(new byte[1], 0, 1)).Throws<NotSupportedException>();
    }

    /// <summary>The array overload preserves the byte budget and recognizes exact EOF.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ArrayReadShouldRespectBudget()
    {
        const int DestinationOffset = 1;
        byte[] payload = [0x12, 0x34];
        await using MemoryStream source = new(payload);
        await using HttpResponseBodyStream stream = new(source, ResponseUrl, payload.Length, CancellationToken.None);
        Func<byte[], int, int, CancellationToken, Task<int>> readArrayAsync = stream.ReadAsync;
        var buffer = new byte[payload.Length + DestinationOffset];

        await Assert.That(await readArrayAsync(buffer, DestinationOffset, payload.Length, CancellationToken.None)).IsEqualTo(payload.Length);
        await Assert.That(buffer[DestinationOffset..]).IsEquivalentTo(payload);
        await Assert.That(await readArrayAsync(buffer, 0, buffer.Length, CancellationToken.None)).IsEqualTo(0);
    }

    /// <summary>An independent reader token cancels the read.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task IndependentReadCancellationShouldBeHonored()
    {
        await using MemoryStream source = new([1]);
        using CancellationTokenSource response = new();
        using CancellationTokenSource reader = new();
        await using HttpResponseBodyStream stream = new(source, ResponseUrl, source.Length, response.Token);
        await reader.CancelAsync();
        await Assert.That(async () => await stream.ReadAsync(new byte[1].AsMemory(), reader.Token)).Throws<OperationCanceledException>();
    }

    /// <summary>Returns the value decoded from a complete response within the byte limit.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ResponseReadShouldReturnDecodedValue()
    {
        const byte Payload = 0x12;
        using HttpResponseMessage response = new() { Content = new ByteArrayContent([Payload]), };
        var value = await HttpService.ReadResponseAsync(
            response,
            ResponseUrl,
            1,
            null,
            static async (stream, token) =>
            {
                var buffer = new byte[1];
                await stream.ReadExactlyAsync(buffer.AsMemory(), token);
                return buffer[0];
            },
            CancellationToken.None);

        await Assert.That(value).IsEqualTo(Payload);
    }

    /// <summary>A response read deadline becomes a timeout with the cancellation cause preserved.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ResponseDeadlineShouldBecomeTimeout()
    {
        using HttpResponseMessage response = new() { Content = new ByteArrayContent([1]), };
        await Assert.That(async () => await HttpService.ReadResponseAsync(
            response,
            ResponseUrl,
            null,
            TimeSpan.FromMilliseconds(1),
            static async (_, token) =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return 0;
            },
            CancellationToken.None)).Throws<TimeoutException>();
    }

    /// <summary>Caller cancellation propagates without becoming a response timeout.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task CallerCancellationShouldRemainCancellation()
    {
        using HttpResponseMessage response = new() { Content = new ByteArrayContent([1]), };
        using CancellationTokenSource caller = new();
        await Assert.That(async () => await HttpService.ReadResponseAsync(
            response,
            ResponseUrl,
            null,
            null,
            async (_, token) =>
            {
                await caller.CancelAsync();
                return await Task.FromCanceled<int>(token);
            },
            caller.Token)).Throws<OperationCanceledException>();
    }
}
