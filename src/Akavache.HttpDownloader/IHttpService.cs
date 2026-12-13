// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if NET47_OR_GREATER
using System.Net.Http;
#endif

#if REACTIVE_SHIM
namespace Akavache.Reactive;
#else
namespace Akavache;
#endif

/// <summary>Represents a service that provides HTTP functionality for downloading and caching web resources.</summary>
/// <remarks>
/// Overloads without an explicit cache key cache only headerless GET requests. Callers caching any
/// method or header variant must provide a non-secret key that partitions identities and representations.
/// </remarks>
public interface IHttpService
{
    /// <summary>Downloads data from a URL; only a headerless GET uses the URL cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url);

    /// <summary>Downloads data from a URL; only a headerless GET uses the URL cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method);

    /// <summary>Downloads data from a URL; requests with supplied headers are not cached.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers);

    /// <summary>Downloads data from a URL; only a headerless GET uses the URL cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways);

    /// <summary>Downloads data from a URL; only a headerless GET uses the URL cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
    /// <param name="absoluteExpiration">An optional expiration date for the cached data.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways, DateTimeOffset? absoluteExpiration);

    /// <summary>Downloads a URL, optionally bypassing the cache, using the default method and no extra headers.</summary>
    /// <param name="blobCache">The cache to read from and write to.</param>
    /// <param name="url">The URL to download.</param>
    /// <param name="fetchAlways">Whether to bypass the cache and always fetch.</param>
    /// <returns>An observable that emits the downloaded bytes.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string url, bool fetchAlways);

    /// <summary>Downloads data from a URL; only a headerless GET uses the URL cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url);

    /// <summary>Downloads data from a URL; only a headerless GET uses the URL cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method);

    /// <summary>Downloads data from a URL; requests with supplied headers are not cached.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers);

    /// <summary>Downloads data from a URL; only a headerless GET uses the URL cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways);

    /// <summary>Downloads data from a URL; only a headerless GET uses the URL cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
    /// <param name="absoluteExpiration">An optional expiration date for the cached data.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways, DateTimeOffset? absoluteExpiration);

    /// <summary>Downloads a URL, optionally bypassing the cache, using the default method and no extra headers.</summary>
    /// <param name="blobCache">The cache to read from and write to.</param>
    /// <param name="url">The URL to download.</param>
    /// <param name="fetchAlways">Whether to bypass the cache and always fetch.</param>
    /// <returns>An observable that emits the downloaded bytes.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, Uri url, bool fetchAlways);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, HttpMethod? method);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
    /// <param name="absoluteExpiration">An optional expiration date for the cached data.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(
        IBlobCache blobCache,
        string key,
        string url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration);

    /// <summary>Downloads a URL under an explicit cache key, optionally bypassing the cache.</summary>
    /// <param name="blobCache">The cache to read from and write to.</param>
    /// <param name="key">The cache key to store the response under.</param>
    /// <param name="url">The URL to download.</param>
    /// <param name="fetchAlways">Whether to bypass the cache and always fetch.</param>
    /// <returns>An observable that emits the downloaded bytes.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, string url, bool fetchAlways);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, HttpMethod? method);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, HttpMethod? method, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways);

    /// <summary>Downloads data from a URL and caches it using a custom cache key.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="key">The custom key to use for the cache entry.</param>
    /// <param name="url">The URL to download from.</param>
    /// <param name="method">The HTTP method to use for the request.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
    /// <param name="absoluteExpiration">An optional expiration date for the cached data.</param>
    /// <returns>An observable that emits the downloaded byte data.</returns>
    IObservable<byte[]> DownloadUrl(
        IBlobCache blobCache,
        string key,
        Uri url,
        HttpMethod? method,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways,
        DateTimeOffset? absoluteExpiration);

    /// <summary>Downloads a URL under an explicit cache key, optionally bypassing the cache.</summary>
    /// <param name="blobCache">The cache to read from and write to.</param>
    /// <param name="key">The cache key to store the response under.</param>
    /// <param name="url">The URL to download.</param>
    /// <param name="fetchAlways">Whether to bypass the cache and always fetch.</param>
    /// <returns>An observable that emits the downloaded bytes.</returns>
    IObservable<byte[]> DownloadUrl(IBlobCache blobCache, string key, Uri url, bool fetchAlways);
}
