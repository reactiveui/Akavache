// Copyright (c) 2019-2026 ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

#if NET47_OR_GREATER
using System.Net.Http;
#endif

#if REACTIVE_SHIM
namespace Akavache.Reactive;
#else
namespace Akavache;
#endif

/// <summary>
/// Provides extension methods for downloading data from URLs with expiration based on relative time intervals from the current time.
/// </summary>
public static class RelativeTimeDownloadExtensions
{
    /// <summary>Extension members for <c>IBlobCache</c>.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    extension(IBlobCache blobCache)
    {
        /// <summary>Downloads data from the specified URL if it is not already in the cache, with expiration based on a relative time span.</summary>
        /// <param name="url">The URL to download if not already in the cache.</param>
        /// <param name="httpMethod">The HTTP method to use for the request.</param>
        /// <param name="expiration">A time span that will be added to the current time to determine expiration.</param>
        /// <returns>An observable that emits the downloaded data when available.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<byte[]> DownloadUrl(string url, HttpMethod httpMethod, TimeSpan expiration) =>
            DownloadStringUrl(blobCache, url, httpMethod, expiration, (IEnumerable<KeyValuePair<string, string>>?)null, false);

        /// <summary>Downloads data from the specified URL if it is not already in the cache, with expiration based on a relative time span.</summary>
        /// <param name="url">The URL to download if not already in the cache.</param>
        /// <param name="httpMethod">The HTTP method to use for the request.</param>
        /// <param name="expiration">A time span that will be added to the current time to determine expiration.</param>
        /// <param name="headers">Optional HTTP headers to include in the request.</param>
        /// <returns>An observable that emits the downloaded data when available.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<byte[]> DownloadUrl(string url, HttpMethod httpMethod, TimeSpan expiration, IEnumerable<KeyValuePair<string, string>>? headers) =>
            DownloadStringUrl(blobCache, url, httpMethod, expiration, headers, false);

        /// <summary>Downloads data from the specified URL if it is not already in the cache, with expiration based on a relative time span.</summary>
        /// <param name="url">The URL to download if not already in the cache.</param>
        /// <param name="httpMethod">The HTTP method to use for the request.</param>
        /// <param name="expiration">A time span that will be added to the current time to determine expiration.</param>
        /// <param name="headers">Optional HTTP headers to include in the request.</param>
        /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
        /// <returns>An observable that emits the downloaded data when available.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<byte[]> DownloadUrl(string url, HttpMethod httpMethod, TimeSpan expiration, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways) =>
            DownloadStringUrl(blobCache, url, httpMethod, expiration, headers, fetchAlways);

        /// <summary>Downloads data from the specified URL if it is not already in the cache, with expiration based on a relative time span.</summary>
        /// <param name="url">The URL to download if not already in the cache.</param>
        /// <param name="httpMethod">The HTTP method to use for the request.</param>
        /// <param name="expiration">A time span that will be added to the current time to determine expiration.</param>
        /// <returns>An observable that emits the downloaded data when available.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<byte[]> DownloadUrl(Uri url, HttpMethod httpMethod, TimeSpan expiration) =>
            blobCache.DownloadUrl(url, httpMethod, expiration, (IEnumerable<KeyValuePair<string, string>>?)null, false);

        /// <summary>Downloads data from the specified URL if it is not already in the cache, with expiration based on a relative time span.</summary>
        /// <param name="url">The URL to download if not already in the cache.</param>
        /// <param name="httpMethod">The HTTP method to use for the request.</param>
        /// <param name="expiration">A time span that will be added to the current time to determine expiration.</param>
        /// <param name="headers">Optional HTTP headers to include in the request.</param>
        /// <returns>An observable that emits the downloaded data when available.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<byte[]> DownloadUrl(Uri url, HttpMethod httpMethod, TimeSpan expiration, IEnumerable<KeyValuePair<string, string>>? headers) =>
            blobCache.DownloadUrl(url, httpMethod, expiration, headers, false);

        /// <summary>Downloads data from the specified URL if it is not already in the cache, with expiration based on a relative time span.</summary>
        /// <param name="url">The URL to download if not already in the cache.</param>
        /// <param name="httpMethod">The HTTP method to use for the request.</param>
        /// <param name="expiration">A time span that will be added to the current time to determine expiration.</param>
        /// <param name="headers">Optional HTTP headers to include in the request.</param>
        /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
        /// <returns>An observable that emits the downloaded data when available.</returns>
        public IObservable<byte[]> DownloadUrl(Uri url, HttpMethod httpMethod, TimeSpan expiration, IEnumerable<KeyValuePair<string, string>>? headers, bool fetchAlways)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            return blobCache.DownloadUrl(url, httpMethod, headers, fetchAlways, blobCache.Scheduler.Now + expiration);
        }
    }

    /// <summary>Downloads a string URL with expiration based on a relative time span.</summary>
    /// <param name="blobCache">The blob cache to store the downloaded data.</param>
    /// <param name="url">The URL to download if not already in the cache.</param>
    /// <param name="httpMethod">The HTTP method to use for the request.</param>
    /// <param name="expiration">A time span that will be added to the current time to determine expiration.</param>
    /// <param name="headers">Optional HTTP headers to include in the request.</param>
    /// <param name="fetchAlways">A value indicating whether to always fetch from the web, bypassing the cache.</param>
    /// <returns>An observable that emits the downloaded data when available.</returns>
    private static IObservable<byte[]> DownloadStringUrl(
        IBlobCache blobCache,
        string url,
        HttpMethod httpMethod,
        TimeSpan expiration,
        IEnumerable<KeyValuePair<string, string>>? headers,
        bool fetchAlways)
    {
        ArgumentExceptionHelper.ThrowIfNull(blobCache);
        return blobCache.DownloadUrlFromString(url, httpMethod, headers, fetchAlways, blobCache.Scheduler.Now + expiration);
    }
}
