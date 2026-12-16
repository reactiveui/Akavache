// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive;
#else
namespace Akavache;
#endif

/// <summary>Applies the response byte budget and cancellation token before bytes reach a reader.</summary>
/// <param name="stream">The HTTP content stream owned by the response.</param>
/// <param name="url">The URL used in limit errors.</param>
/// <param name="limit">The maximum number of bytes the reader can consume.</param>
/// <param name="responseToken">The response cancellation and timeout token.</param>
internal sealed class HttpResponseBodyStream(Stream stream, string url, long limit, CancellationToken responseToken) : Stream
{
    /// <summary>The original byte budget, retained for error messages.</summary>
    private readonly long _limit = limit;

    /// <summary>The remaining number of bytes the reader can consume.</summary>
    private long _remaining = limit;

    /// <inheritdoc />
    public override bool CanRead => stream.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override void Flush() => throw new NotSupportedException();

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException("Use ReadAsync to read HTTP responses.");

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
#if NETFRAMEWORK
    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        _ = buffer.AsSpan(offset, count);
        using var linked = LinkReadCancellation(cancellationToken);
        var bytesRead = await stream.ReadAsync(buffer, offset, GetReadCount(count), linked?.Token ?? responseToken).ConfigureAwait(false);
        return CountRead(bytesRead);
    }
#else
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        using var linked = LinkReadCancellation(cancellationToken);
        var bytesRead = await stream.ReadAsync(buffer[..GetReadCount(buffer.Length)], linked?.Token ?? responseToken).ConfigureAwait(false);
        return CountRead(bytesRead);
    }
#endif

    /// <summary>Includes one extra byte to distinguish an exact-limit response from an overflow.</summary>
    /// <param name="requested">The reader's requested count.</param>
    /// <returns>The maximum count to request from the underlying stream.</returns>
    internal int GetReadCount(int requested) => requested <= _remaining ? requested : (int)_remaining + 1;

    /// <summary>Updates the remaining budget before reporting bytes to the reader.</summary>
    /// <param name="bytesRead">The number of bytes read from the underlying stream.</param>
    /// <returns>The number of bytes the reader can consume.</returns>
    /// <exception cref="System.Net.Http.HttpRequestException">The read exceeded the response byte budget.</exception>
    internal int CountRead(int bytesRead)
    {
        if (bytesRead > _remaining)
        {
            throw HttpService.ResponseTooLarge(url, _limit);
        }

        _remaining -= bytesRead;
        return bytesRead;
    }

    /// <summary>Combines a reader's independent cancellation token with the response token.</summary>
    /// <param name="cancellationToken">The token passed to the current read.</param>
    /// <returns>A linked source when the caller supplies an independent token.</returns>
    internal CancellationTokenSource? LinkReadCancellation(CancellationToken cancellationToken) =>
        cancellationToken.CanBeCanceled && cancellationToken != responseToken
            ? CancellationTokenSource.CreateLinkedTokenSource(responseToken, cancellationToken)
            : null;
}
