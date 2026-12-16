// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>
/// An <see cref="IHttpService"/> stand-in that reproduces the cache-first contract of the real
/// service without any network I/O. When <c>fetchAlways</c> is not set it serves whatever the
/// blob cache already holds under the key and only produces the download payload on a miss;
/// when it is set the payload is produced unconditionally. The payload is deliberately a
/// different length from the images the tests seed, so the byte count a bitmap loader receives
/// says which of the two paths ran. The <c>fetchAlways</c> and <c>absoluteExpiration</c>
/// arguments of the most recent call are recorded so a test can pin down the values a
/// forwarding overload supplied on the caller's behalf.
/// </summary>
internal sealed class CacheBackedHttpService : IHttpService
{
    /// <summary>The width and height of the simulated downloaded image.</summary>
    internal const byte DownloadedPixelDimension = 100;

    /// <summary>Downloaded payload length.</summary>
    internal const int DownloadedPayloadLength = 96;

    /// <summary>The payload every simulated download produces.</summary>
    private static readonly byte[] DownloadedPayload = CreateDownloadedPayload();

    /// <summary>Gets the number of simulated downloads performed so far.</summary>
    internal int DownloadCount { get; private set; }

    /// <summary>Gets the <c>fetchAlways</c> argument of the most recent download call, or <see langword="null"/> when no call has been made.</summary>
    internal bool? LastFetchAlways { get; private set; }

    /// <summary>Gets the <c>absoluteExpiration</c> argument of the most recent download call.</summary>
    internal DateTimeOffset? LastAbsoluteExpiration { get; private set; }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url) =>
        DownloadUrl(blobCache, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method) =>
        DownloadUrl(blobCache, url, method, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        DownloadUrl(blobCache, url, method, headers, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways) =>
        DownloadUrl(blobCache, url, method, headers, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(
        IBlobCache blobCache,
        string url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration) =>
        Download(blobCache, url, fetchAlways, absoluteExpiration);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, bool fetchAlways) =>
        DownloadUrl(blobCache, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url) =>
        DownloadUrl(blobCache, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method) =>
        DownloadUrl(blobCache, url, method, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        DownloadUrl(blobCache, url, method, headers, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways) =>
        DownloadUrl(blobCache, url, method, headers, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(
        IBlobCache blobCache,
        Uri url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration) =>
        Download(blobCache, url?.ToString() ?? string.Empty, fetchAlways, absoluteExpiration);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, bool fetchAlways) =>
        DownloadUrl(blobCache, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url) =>
        DownloadUrl(blobCache, key, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, HttpMethod? method) =>
        DownloadUrl(blobCache, key, url, method, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        DownloadUrl(blobCache, key, url, method, headers, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways) =>
        DownloadUrl(blobCache, key, url, method, headers, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(
        IBlobCache blobCache,
        string key,
        string url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration) =>
        Download(blobCache, key, fetchAlways, absoluteExpiration);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, bool fetchAlways) =>
        DownloadUrl(blobCache, key, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url) =>
        DownloadUrl(blobCache, key, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, HttpMethod? method) =>
        DownloadUrl(blobCache, key, url, method, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        DownloadUrl(blobCache, key, url, method, headers, false, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways) =>
        DownloadUrl(blobCache, key, url, method, headers, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(
        IBlobCache blobCache,
        string key,
        Uri url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration) =>
        Download(blobCache, key, fetchAlways, absoluteExpiration);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, bool fetchAlways) =>
        DownloadUrl(blobCache, key, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, fetchAlways, (DateTimeOffset?)null);

    /// <summary>Creates the bounded PNG-shaped payload emitted by simulated downloads.</summary>
    /// <returns>A payload with valid dimensions and the documented byte length.</returns>
    private static byte[] CreateDownloadedPayload()
    {
        var payload = new byte[DownloadedPayloadLength];
        payload[0] = 0x89;
        payload[1] = 0x50;
        payload[2] = 0x4E;
        payload[3] = 0x47;
        payload[4] = 0x0D;
        payload[5] = 0x0A;
        payload[6] = 0x1A;
        payload[7] = 0x0A;
        payload[11] = 0x0D;
        payload[12] = 0x49;
        payload[13] = 0x48;
        payload[14] = 0x44;
        payload[15] = 0x52;
        payload[19] = DownloadedPixelDimension;
        payload[23] = DownloadedPixelDimension;
        return payload;
    }

    /// <summary>Records the request arguments and serves the response from the cache unless the caller demanded a fresh fetch.</summary>
    /// <param name="blobCache">The cache the request was made against.</param>
    /// <param name="key">The cache key the response is stored under.</param>
    /// <param name="fetchAlways">Whether the caller asked for the cache to be bypassed.</param>
    /// <param name="absoluteExpiration">The expiration the caller asked for.</param>
    /// <returns>An observable emitting either the cached bytes or the simulated download payload.</returns>
    private IObservable<byte[]> Download(IBlobCache blobCache, string key, bool fetchAlways, DateTimeOffset? absoluteExpiration)
    {
        LastFetchAlways = fetchAlways;
        LastAbsoluteExpiration = absoluteExpiration;

        var fetch = Signal.Defer(() =>
        {
            DownloadCount++;
            return Signal.Return(DownloadedPayload);
        });

        return fetchAlways
            ? fetch
            : blobCache.Get(key).Select(static bytes => bytes ?? []).Catch<byte[], Exception>(_ => fetch);
    }
}
