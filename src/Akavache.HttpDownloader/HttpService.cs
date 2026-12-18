// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Runtime.CompilerServices;
#if NET47_OR_GREATER
using System.Net.Http;
#endif

#if REACTIVE_SHIM
namespace Akavache.Reactive;
#else
namespace Akavache;
#endif

/// <summary>Provides a default implementation of HTTP service functionality for Akavache.</summary>
[System.Diagnostics.DebuggerDisplay("{HttpClient}")]
public class HttpService : IHttpService, IDisposable
{
    /// <summary>Maximum decompressed response bytes accepted by the default service.</summary>
    internal const int DefaultMaximumResponseBytes = 32 * 1024 * 1024;

    /// <summary>Retry count applied when a caller does not state one.</summary>
    internal const int DefaultRetryCount = 3;

    /// <summary>Buffer size used to publish a response as a sequence of bytes.</summary>
    internal const int ByteSequenceBufferSize = 8 * 1024;

    /// <summary>Request timeout applied when a caller does not state one.</summary>
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    /// <summary>1 if disposed, 0 otherwise.</summary>
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="HttpService"/> class.</summary>
    public HttpService()
        : this(DefaultTimeout)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="HttpService"/> class with a default body read timeout.</summary>
    /// <param name="responseReadTimeout">The default timeout for reading the response body.</param>
    internal HttpService(TimeSpan responseReadTimeout)
    {
        HttpClientHandler handler = new() { CheckCertificateRevocationList = true, };
        if (handler.SupportsAutomaticDecompression)
        {
            handler.AutomaticDecompression = DecompressionMethods.GZip
                                             | DecompressionMethods.Deflate;
        }

        HttpClient = new(handler);
        ResponseReadTimeout = responseReadTimeout;
    }

    /// <summary>Gets or sets the HTTP client used for making web requests.</summary>
    public HttpClient HttpClient { get; set; }

    /// <summary>Gets the maximum decompressed response size in bytes. The default is 32 MiB.</summary>
    /// <remarks>A configured limit also honors a smaller <see cref="HttpClient.MaxResponseContentBufferSize"/>.
    /// Set this property to <see langword="null"/> to remove the response size limit.</remarks>
    public long? MaximumResponseBytes { get; init; } = DefaultMaximumResponseBytes;

    /// <summary>Gets the timeout applied while streaming a response body. The default is 15 seconds.</summary>
    /// <remarks>Set this property to <see langword="null"/> to disable the body read timer. The request timeout still applies while waiting for headers.</remarks>
    public TimeSpan? ResponseReadTimeout { get; init; }

    /// <summary>Gets the effective streaming limit, including a stricter limit configured on the client.</summary>
    internal long? EffectiveMaximumResponseBytes => MaximumResponseBytes is { } maximum
        ? Math.Min(maximum, HttpClient.MaxResponseContentBufferSize)
        : null;

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url) =>
        DownloadStringUrl(blobCache, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method) =>
        DownloadStringUrl(blobCache, url, method, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        DownloadStringUrl(blobCache, url, method, headers, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways) =>
        DownloadStringUrl(blobCache, url, method, headers, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(
        IBlobCache blobCache,
        string url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration) =>
        DownloadStringUrl(blobCache, url, method, headers, fetchAlways, absoluteExpiration);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, bool fetchAlways) =>
        DownloadStringUrl(blobCache, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url) =>
        DownloadUrl(blobCache, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method) =>
        DownloadUrl(blobCache, url, method, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        DownloadUrl(blobCache, url, method, headers, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways) =>
        DownloadUrl(blobCache, url, method, headers, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc />
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways, DateTimeOffset? absoluteExpiration)
    {
        ArgumentExceptionHelper.ThrowIfNull(url);
        ArgumentExceptionHelper.ThrowIfNull(blobCache);

        method ??= HttpMethod.Get;
        return MustBypassUrlCache(method, headers)
            ? DownloadWithoutCaching(url, method, headers, absoluteExpiration)
            : DownloadUrl(blobCache, url.ToString(), url, method, headers, fetchAlways, absoluteExpiration);
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, bool fetchAlways) =>
        DownloadUrl(blobCache, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url) =>
        DownloadKeyedStringUrl(blobCache, key, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, HttpMethod? method) =>
        DownloadKeyedStringUrl(blobCache, key, url, method, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        DownloadKeyedStringUrl(blobCache, key, url, method, headers, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways) =>
        DownloadKeyedStringUrl(blobCache, key, url, method, headers, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(
        IBlobCache blobCache,
        string key,
        string url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration) =>
        DownloadKeyedStringUrl(blobCache, key, url, method, headers, fetchAlways, absoluteExpiration);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, bool fetchAlways) =>
        DownloadKeyedStringUrl(blobCache, key, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url) =>
        DownloadUrl(blobCache, key, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, HttpMethod? method) =>
        DownloadUrl(blobCache, key, url, method, (IEnumerable<KeyValuePair<string, string>>?)null, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        DownloadUrl(blobCache, key, url, method, headers, false, (DateTimeOffset?)null);

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways) =>
        DownloadUrl(blobCache, key, url, method, headers, fetchAlways, (DateTimeOffset?)null);

    /// <inheritdoc />
    public IObservable<byte[]> DownloadUrl(
        IBlobCache blobCache,
        string key,
        Uri url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration)
    {
        ArgumentExceptionHelper.ThrowIfNull(blobCache);

        method ??= HttpMethod.Get;

        var doFetch = MakeWebRequest(url, method, headers)
            .SelectMany(x => ProcessWebResponse(x, url.OriginalString, absoluteExpiration, EffectiveMaximumResponseBytes, ResponseReadTimeout));
        var fetchAndCache = doFetch.SelectMany(x => new SelectConstantObservable<RxVoid, byte[]>(blobCache.Insert(key, x, absoluteExpiration), x));

        var ret = !fetchAlways ? blobCache.Get(key).Catch<byte[]?, Exception>(_ => fetchAndCache).Select(static x => x ?? []) : fetchAndCache;

        return ret.Multicast(new AsyncSignal<byte[]>()).RefCount();
    }

    /// <inheritdoc />
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, bool fetchAlways) =>
        DownloadUrl(blobCache, key, url, (HttpMethod?)null, (IEnumerable<KeyValuePair<string, string>>?)null, fetchAlways, (DateTimeOffset?)null);

    /// <summary>Gets a URL and reads its response stream directly into a value.</summary>
    /// <typeparam name="T">The type produced by the response reader.</typeparam>
    /// <param name="url">The URL to download.</param>
    /// <param name="readResponse">The asynchronous reader. Finish reading before returning and pass the supplied token to reads.</param>
    /// <returns>An observable that fetches and reads the response on each subscription.</returns>
    /// <remarks>The response stream supports asynchronous reads and is disposed when the reader finishes. The response is fetched without caching.</remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IObservable<T> DownloadUrl<T>(Uri url, Func<Stream, CancellationToken, Task<T>> readResponse) =>
        DownloadUrl(url, HttpMethod.Get, null, readResponse, CancellationToken.None);

    /// <summary>Sends a request and reads its response stream directly into a value.</summary>
    /// <typeparam name="T">The type produced by the response reader.</typeparam>
    /// <param name="url">The URL to download.</param>
    /// <param name="method">The HTTP method to use.</param>
    /// <param name="headers">Optional request headers.</param>
    /// <param name="readResponse">The asynchronous reader. Finish reading before returning and pass the supplied token to reads.</param>
    /// <param name="cancellationToken">The token that cancels the request and response read.</param>
    /// <returns>An observable that fetches and reads the response on each subscription.</returns>
    /// <remarks>The response stream supports asynchronous reads and is disposed when the reader finishes. The response is fetched without caching.</remarks>
    public IObservable<T> DownloadUrl<T>(
        Uri url,
        HttpMethod method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        Func<Stream, CancellationToken, Task<T>> readResponse,
        CancellationToken cancellationToken)
    {
        ArgumentExceptionHelper.ThrowIfNull(url);
        ArgumentExceptionHelper.ThrowIfNull(method);
        ArgumentExceptionHelper.ThrowIfNull(readResponse);

        return Signal.FromAsync(token => ReadUrlResponseAsync(url, method, headers, readResponse, token), cancellationToken);
    }

    /// <summary>Gets a URL and emits its response bytes in order as they arrive.</summary>
    /// <param name="url">The URL to download.</param>
    /// <returns>An observable that starts a download on each subscription. Disposing the subscription cancels the download.</returns>
    /// <remarks>The response is fetched without caching. The configured byte limit and body read timeout apply.</remarks>
    public IObservable<byte> StreamBytes(Uri url)
    {
        ArgumentExceptionHelper.ThrowIfNull(url);

        return Signal.Create<byte>(async (observer, token) =>
        {
            _ = await ReadUrlResponseAsync(
                url,
                HttpMethod.Get,
                null,
                (stream, readToken) => PublishResponseBytesAsync(stream, observer, readToken),
                token).ConfigureAwait(false);
            observer.OnCompleted();
            return EmptyDisposable.Instance;
        });
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Builds an <see cref="HttpRequestMessage"/> for the specified URI, method, and headers.</summary>
    /// <param name="uri">The target URI.</param>
    /// <param name="method">The HTTP method.</param>
    /// <param name="headers">Optional request headers.</param>
    /// <returns>A configured request message.</returns>
    internal static HttpRequestMessage CreateWebRequest(Uri uri, HttpMethod method, IEnumerable<KeyValuePair<string, string>>? headers)
    {
        HttpRequestMessage request = new(method, uri);

        if (headers is not null)
        {
            foreach (var x in headers)
            {
                _ = request.Headers.TryAddWithoutValidation(x.Key, x.Value);
            }
        }

        return request;
    }

    /// <summary>Reads the response body as a byte array, throwing if the response status indicates failure.</summary>
    /// <param name="responseMessage">The HTTP response to process.</param>
    /// <param name="url">The original request URL, used in error messages.</param>
    /// <param name="absoluteExpiration">The requested absolute expiration, used in error messages.</param>
    /// <returns>An observable that emits the response bytes.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<byte[]> ProcessWebResponse(HttpResponseMessage responseMessage, string url, DateTimeOffset? absoluteExpiration) =>
        ProcessWebResponse(responseMessage, url, absoluteExpiration, DefaultMaximumResponseBytes, DefaultTimeout);

    /// <summary>Streams a successful response through a decompressed-byte limit.</summary>
    /// <param name="responseMessage">The HTTP response to process.</param>
    /// <param name="url">The original request URL, used in error messages.</param>
    /// <param name="absoluteExpiration">The requested absolute expiration, used in error messages.</param>
    /// <param name="maximumResponseBytes">The maximum number of response bytes to accept.</param>
    /// <param name="timeout">The timeout applied while reading the response stream.</param>
    /// <returns>An observable that emits the bounded response bytes.</returns>
    internal static IObservable<byte[]> ProcessWebResponse(
        HttpResponseMessage responseMessage,
        string url,
        DateTimeOffset? absoluteExpiration,
        long? maximumResponseBytes,
        TimeSpan? timeout)
    {
        if (!responseMessage.IsSuccessStatusCode)
        {
            var exception = new HttpRequestException($"[{responseMessage.StatusCode}] Http Failure to {url} with expiry {absoluteExpiration}: {responseMessage.ReasonPhrase}");
            responseMessage.Dispose();
            return new ImmediateThrowSignal<byte[]>(exception);
        }

        return Signal.FromAsync(async cancellationToken =>
        {
            using (responseMessage)
            {
                return await ReadResponseAsync(responseMessage, url, maximumResponseBytes, timeout, BufferResponseAsync, cancellationToken)
                    .ConfigureAwait(false);
            }
        });
    }

    /// <summary>Reads the response body as a byte array, throwing if the response status indicates failure.</summary>
    /// <param name="responseMessage">The HTTP response to process.</param>
    /// <param name="url">The original request URI, used in error messages.</param>
    /// <param name="absoluteExpiration">The requested absolute expiration, used in error messages.</param>
    /// <returns>An observable that emits the response bytes.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<byte[]> ProcessWebResponse(HttpResponseMessage responseMessage, Uri url, DateTimeOffset? absoluteExpiration) =>
        ProcessWebResponse(responseMessage, url.OriginalString, absoluteExpiration);

    /// <summary>Runs a reader against the response stream with the service's body limits.</summary>
    /// <typeparam name="T">The type produced by the response reader.</typeparam>
    /// <param name="responseMessage">The response whose content is read.</param>
    /// <param name="url">The request URL used in limit errors.</param>
    /// <param name="maximumResponseBytes">The largest accepted response body.</param>
    /// <param name="timeout">The timeout applied to streaming reads.</param>
    /// <param name="readResponse">The reader that consumes the response stream.</param>
    /// <param name="cancellationToken">An optional caller cancellation token.</param>
    /// <returns>The result produced by the reader.</returns>
    /// <exception cref="HttpRequestException">The response body exceeds the configured byte limit.</exception>
    /// <exception cref="TimeoutException">The response body read times out.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels the response body read.</exception>
    internal static async Task<T> ReadResponseAsync<T>(
        HttpResponseMessage responseMessage,
        string url,
        long? maximumResponseBytes,
        TimeSpan? timeout,
        Func<Stream, CancellationToken, Task<T>> readResponse,
        CancellationToken cancellationToken)
    {
        var limit = maximumResponseBytes.GetValueOrDefault(long.MaxValue);
        if (limit < 0 || responseMessage.Content.Headers.ContentLength > limit)
        {
            throw ResponseTooLarge(url, limit);
        }

        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout > TimeSpan.Zero)
        {
            linkedCancellation.CancelAfter(timeout.Value);
        }

        T result;
        try
        {
#if NETFRAMEWORK
            using var responseStream = await responseMessage.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using HttpResponseBodyStream stream = new(responseStream, url, limit, linkedCancellation.Token);
#else
            await using var responseStream = await responseMessage.Content.ReadAsStreamAsync(linkedCancellation.Token).ConfigureAwait(false);
            await using HttpResponseBodyStream stream = new(responseStream, url, limit, linkedCancellation.Token);
#endif
            result = await readResponse(stream, linkedCancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (linkedCancellation.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"HTTP response body from {url} exceeded the {timeout} read timeout.", exception);
        }

        return result;
    }

    /// <summary>Buffers the response for the byte-oriented blob cache API.</summary>
    /// <param name="stream">The bounded response stream.</param>
    /// <param name="cancellationToken">The token that cancels the copy.</param>
    /// <returns>The bytes to store in the cache.</returns>
    internal static async Task<byte[]> BufferResponseAsync(Stream stream, CancellationToken cancellationToken)
    {
#if NETFRAMEWORK
        const int CopyBufferSize = 81_920;
        using MemoryStream body = new();
        await stream.CopyToAsync(body, CopyBufferSize, cancellationToken).ConfigureAwait(false);
#else
        await using MemoryStream body = new();
        await stream.CopyToAsync(body, cancellationToken).ConfigureAwait(false);
#endif
        return body.ToArray();
    }

    /// <summary>Notifies the observer as each response block arrives.</summary>
    /// <param name="stream">The bounded response stream.</param>
    /// <param name="observer">The observer receiving response bytes in order.</param>
    /// <param name="cancellationToken">The token that cancels the download and stops notifications.</param>
    /// <returns>A completion signal after the last byte.</returns>
    internal static async Task<RxVoid> PublishResponseBytesAsync(Stream stream, IObserver<byte> observer, CancellationToken cancellationToken)
    {
        var buffer = new byte[ByteSequenceBufferSize];
        int count;
#if NETFRAMEWORK
        while ((count = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) != 0)
#else
        while ((count = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) != 0)
#endif
        {
            for (var index = 0; index < count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                observer.OnNext(buffer[index]);
            }
        }

        return default;
    }

    /// <summary>Creates the consistent exception used when a response exceeds its byte limit.</summary>
    /// <param name="url">The request URL.</param>
    /// <param name="maximumResponseBytes">The configured byte limit.</param>
    /// <returns>An HTTP request exception describing the rejected response.</returns>
    internal static HttpRequestException ResponseTooLarge(string url, long maximumResponseBytes) =>
        new($"HTTP response body from {url} exceeds the {maximumResponseBytes}-byte limit.");

    /// <summary>Determines whether a request variant is unsafe to store under a URL-only key.</summary>
    /// <param name="method">The effective HTTP method.</param>
    /// <param name="headers">The caller-supplied HTTP request headers.</param>
    /// <returns><see langword="true"/> when the request must bypass the URL-only cache.</returns>
    internal static bool MustBypassUrlCache(HttpMethod method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        !HttpMethod.Get.Equals(method) || headers is not null;

    /// <summary>Sends a request and owns the response for the lifetime of the reader.</summary>
    /// <typeparam name="T">The type produced by the response reader.</typeparam>
    /// <param name="url">The URL to download.</param>
    /// <param name="method">The HTTP method to use.</param>
    /// <param name="headers">Optional request headers.</param>
    /// <param name="readResponse">The reader that consumes the response stream.</param>
    /// <param name="cancellationToken">The token that cancels the request and response read.</param>
    /// <returns>The result produced by the reader.</returns>
    internal async Task<T> ReadUrlResponseAsync<T>(
        Uri url,
        HttpMethod method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        Func<Stream, CancellationToken, Task<T>> readResponse,
        CancellationToken cancellationToken)
    {
        using var response = await MakeWebRequest(url, method, headers).ToTask(cancellationToken).ConfigureAwait(false);
        _ = response.EnsureSuccessStatusCode();
        return await ReadResponseAsync(response, url.OriginalString, EffectiveMaximumResponseBytes, ResponseReadTimeout, readResponse, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Downloads a string URL through the URL-only request-variant policy.</summary>
    /// <param name="blobCache">The cache to download into.</param>
    /// <param name="url">The URL to download.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">An optional collection containing HTTP request headers.</param>
    /// <param name="fetchAlways">Whether to bypass the cache and always fetch.</param>
    /// <param name="absoluteExpiration">An optional expiration for a cacheable GET or HTTP error details.</param>
    /// <returns>An observable that emits the downloaded bytes.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal IObservable<byte[]> DownloadStringUrl(
        IBlobCache blobCache,
        string url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration)
    {
        ArgumentExceptionHelper.ThrowIfNull(blobCache);
        ArgumentValidation.ThrowIfNullOrWhiteSpace(url);

        method ??= HttpMethod.Get;
        return MustBypassUrlCache(method, headers)
            ? DownloadWithoutCaching(new(url), method, headers, absoluteExpiration)
            : DownloadKeyedStringUrl(blobCache, url, url, method, headers, fetchAlways, absoluteExpiration);
    }

    /// <summary>Downloads a request variant without consulting or populating the shared URL cache.</summary>
    /// <param name="url">The URL to download.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">The caller-supplied HTTP request headers.</param>
    /// <param name="absoluteExpiration">An optional expiration included in HTTP error details.</param>
    /// <returns>An observable that emits the downloaded bytes.</returns>
    internal IObservable<byte[]> DownloadWithoutCaching(
        Uri url,
        HttpMethod method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        DateTimeOffset? absoluteExpiration)
    {
        var download = MakeWebRequest(url, method, headers)
            .SelectMany(x => ProcessWebResponse(x, url.OriginalString, absoluteExpiration, EffectiveMaximumResponseBytes, ResponseReadTimeout));
        return download.Multicast(new AsyncSignal<byte[]>()).RefCount();
    }

    /// <summary>Sends one request attempt with linked caller and timeout cancellation.</summary>
    /// <param name="uri">The URI to make the request to.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="content">Optional content to send with the request.</param>
    /// <param name="timeout">The timeout duration for this attempt.</param>
    /// <param name="cancellationToken">The token canceled when the observable subscription is disposed.</param>
    /// <returns>The response after its headers arrive.</returns>
    /// <exception cref="TimeoutException">The request does not produce response headers before the configured timeout.</exception>
    internal async Task<HttpResponseMessage> SendRequestAttemptAsync(
        Uri uri,
        HttpMethod method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        string? content,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var attemptCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout != Timeout.InfiniteTimeSpan)
        {
            attemptCancellation.CancelAfter(timeout);
        }

        try
        {
            using var httpRequest = CreateWebRequest(uri, method, headers);
            if (content is not null)
            {
                httpRequest.Content = new StringContent(content);
            }

            return await HttpClient.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, attemptCancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (attemptCancellation.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"HTTP request to {uri} exceeded the {timeout} timeout.", exception);
        }
    }

    /// <summary>Makes a web request to the specified URI.</summary>
    /// <param name="uri">The URI to make the request to.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <returns>An observable that emits the HTTP response message.</returns>
    protected internal virtual IObservable<HttpResponseMessage> MakeWebRequest(Uri uri, HttpMethod method) =>
        MakeWebRequest(uri, method, (IEnumerable<KeyValuePair<string, string>>?)null, (string?)null, DefaultRetryCount, (TimeSpan?)null);

    /// <summary>Makes a web request to the specified URI.</summary>
    /// <param name="uri">The URI to make the request to.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <returns>An observable that emits the HTTP response message.</returns>
    protected internal virtual IObservable<HttpResponseMessage> MakeWebRequest(Uri uri, HttpMethod method, IEnumerable<KeyValuePair<string, string>>? headers) =>
        MakeWebRequest(uri, method, headers, (string?)null, DefaultRetryCount, (TimeSpan?)null);

    /// <summary>Makes a web request to the specified URI.</summary>
    /// <param name="uri">The URI to make the request to.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="content">Optional content to send with the request.</param>
    /// <returns>An observable that emits the HTTP response message.</returns>
    protected internal virtual IObservable<HttpResponseMessage> MakeWebRequest(Uri uri, HttpMethod method, IEnumerable<KeyValuePair<string, string>>? headers, string? content) =>
        MakeWebRequest(uri, method, headers, content, DefaultRetryCount, (TimeSpan?)null);

    /// <summary>Makes a web request to the specified URI.</summary>
    /// <param name="uri">The URI to make the request to.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="content">Optional content to send with the request.</param>
    /// <param name="retries">The number of retry attempts for failed requests.</param>
    /// <returns>An observable that emits the HTTP response message.</returns>
    protected internal virtual IObservable<HttpResponseMessage> MakeWebRequest(Uri uri, HttpMethod method, IEnumerable<KeyValuePair<string, string>>? headers, string? content, int retries) =>
        MakeWebRequest(uri, method, headers, content, retries, (TimeSpan?)null);

    /// <summary>Makes a web request to the specified URI.</summary>
    /// <param name="uri">The URI to make the request to.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="content">Optional content to send with the request.</param>
    /// <param name="retries">The number of retry attempts for failed requests.</param>
    /// <param name="timeout">The timeout duration for the request.</param>
    /// <returns>An observable that emits the HTTP response message.</returns>
    protected internal virtual IObservable<HttpResponseMessage> MakeWebRequest(
        Uri uri,
        HttpMethod method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        string? content,
        int retries,
        TimeSpan? timeout)
    {
        // Retry counts total attempts. A zero count here still makes the initial request.
        var attemptCount = retries > 0 ? retries : 1;
        var requestTimeout = timeout ?? DefaultTimeout;

        return Signal.FromAsync(async cancellationToken =>
        {
            for (var attempt = 1; true; attempt++)
            {
                try
                {
                    return await SendRequestAttemptAsync(uri, method, headers, content, requestTimeout, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested && attempt < attemptCount)
                {
                    // SendRequestAttemptAsync unwinds the canceled attempt before the next iteration starts.
                }
            }
        });
    }

    /// <summary>Releases the resources used by the <see cref="HttpService"/>.</summary>
    /// <param name="isDisposing">true to release both managed and unmanaged resources; false to release only unmanaged resources.</param>
    protected virtual void Dispose(bool isDisposing)
    {
        if (!isDisposing || Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        HttpClient.Dispose();
    }

    /// <summary>Downloads a string URL under an explicit cache key.</summary>
    /// <param name="blobCache">The cache to download into.</param>
    /// <param name="key">The cache key to store the response under.</param>
    /// <param name="url">The URL to download.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">An optional collection containing HTTP request headers.</param>
    /// <param name="fetchAlways">Whether to bypass the cache and always fetch.</param>
    /// <param name="absoluteExpiration">An optional expiration date for the cached data.</param>
    /// <returns>An observable that emits the downloaded bytes.</returns>
    private IObservable<byte[]> DownloadKeyedStringUrl(
        IBlobCache blobCache,
        string key,
        string url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration)
    {
        ArgumentExceptionHelper.ThrowIfNull(blobCache);

        method ??= HttpMethod.Get;

        var doFetch = MakeWebRequest(new(url), method, headers)
            .SelectMany(x => ProcessWebResponse(x, url, absoluteExpiration, EffectiveMaximumResponseBytes, ResponseReadTimeout));
        var fetchAndCache = doFetch.SelectMany(x => new SelectConstantObservable<RxVoid, byte[]>(blobCache.Insert(key, x, absoluteExpiration), x));

        var ret = !fetchAlways ? blobCache.Get(key).Catch<byte[]?, Exception>(_ => fetchAndCache) : fetchAndCache;

        return ret.Multicast(new AsyncSignal<byte[]?>()).RefCount().Select(static x => x ?? []);
    }

    /// <summary>Provides a fast-failing HTTP service that reduces retries and timeouts to speed up tests.</summary>
    [System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
    public class FastHttpService : HttpService
    {
        /// <summary>Retry count this fast variant applies when a caller does not state one.</summary>
        internal const int FastDefaultRetryCount = 0;

        /// <summary>Timeout this fast variant applies when a caller does not state one.</summary>
        internal static readonly TimeSpan FastDefaultTimeout = TimeSpan.FromSeconds(2);

        /// <summary>The number of retry attempts configured for outgoing requests.</summary>
        private readonly int _retries;

        /// <summary>The request timeout configured for outgoing requests.</summary>
        private readonly TimeSpan _timeout;

        /// <summary>Initializes a new instance of the <see cref="FastHttpService"/> class that does not retry and times out after two seconds.</summary>
        public FastHttpService()
            : this(FastDefaultRetryCount, FastDefaultTimeout)
        {
        }

        /// <summary>Initializes a new instance of the <see cref="FastHttpService"/> class that times out after two seconds.</summary>
        /// <param name="retries">The number of retry attempts to use.</param>
        public FastHttpService(int retries)
            : this(retries, FastDefaultTimeout)
        {
        }

        /// <summary>Initializes a new instance of the <see cref="FastHttpService"/> class.</summary>
        /// <param name="retries">The number of retry attempts to use.</param>
        /// <param name="timeout">The timeout duration to use.</param>
        public FastHttpService(int retries, TimeSpan timeout)
            : base(timeout)
        {
            _retries = retries;
            _timeout = timeout;

            // Also bound the client itself so it honors the same timeout.
            try
            {
                HttpClient.Timeout = _timeout;
            }
            catch (ArgumentOutOfRangeException)
            {
                // MakeWebRequest still enforces timeouts outside HttpClient's supported range.
            }
        }

        /// <inheritdoc />
        /// <remarks>The caller's retry count and timeout are ignored; the fast variant exists to bound how long a test can wait.</remarks>
        protected internal override IObservable<HttpResponseMessage> MakeWebRequest(
            Uri uri,
            HttpMethod method,
            IEnumerable<KeyValuePair<string, string>>? headers,
            string? content,
            int retries,
            TimeSpan? timeout) =>
            base.MakeWebRequest(uri, method, headers, content, _retries, _timeout);
    }
}
