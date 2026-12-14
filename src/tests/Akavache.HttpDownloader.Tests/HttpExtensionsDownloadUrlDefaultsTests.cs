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
/// Tests for the <c>DownloadUrl</c> cache extensions that omit arguments and let the extension fill
/// them in. Each test pins the request the overload produces and the effect of the value it supplied
/// for the argument the caller left out.
/// </summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[Category("Akavache")]
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Usage",
    "CA2234:Pass System.Uri objects instead of strings",
    Justification = "These tests exist to exercise the string-URL overloads of the public Akavache API. "
        + "Each is paired with a Uri twin, so calling the Uri overload here would delete the only "
        + "coverage the string overloads have.")]
public class HttpExtensionsDownloadUrlDefaultsTests
{
    /// <summary>An absolute URL whose <see cref="Uri"/> form round-trips to the same text, so the cache key it produces is predictable.</summary>
    private const string SampleUrl = "http://localhost/data";

    /// <summary>The cache key supplied to the overloads that take one.</summary>
    private const string ExplicitKey = "explicit-key";

    /// <summary>How far in the past the expiration-taking overloads are pointed, so the stored entry lapses at once.</summary>
    private const int LapsedMinutes = 1;

    /// <summary>The expected number of requests when each identity fetches its own response.</summary>
    private const int ExpectedAuthorizationRequestCount = 2;

    /// <summary>The <see cref="Uri"/> form of <see cref="SampleUrl"/>.</summary>
    private static readonly Uri SampleUri = new(SampleUrl);

    /// <summary>An identity-bearing header collection whose value must never select a shared URL-only cache entry.</summary>
    private static readonly KeyValuePair<string, string>[] SampleHeaders = [new("Authorization", "Bearer test-token")];

    /// <summary>A method-only non-GET download sends no headers and never uses the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithMethodShouldSendNoHeadersAndNotCache() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUrl, HttpMethod.Post),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: null);

    /// <summary>A download given headers sends them and never uses the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithHeadersShouldSendThemAndNotCache() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUrl, HttpMethod.Get, SampleHeaders),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: SampleHeaders);

    /// <summary>Different authorization identities always reach the origin and receive their own response.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task DownloadUrlWithDifferentAuthorizationHeadersShouldNotShareAResponse()
    {
        KeyValuePair<string, string>[] firstIdentity = [new("Authorization", "Bearer first-user")];
        KeyValuePair<string, string>[] secondIdentity = [new("Authorization", "Bearer second-user")];
        using RecordingHttpService service = new();
        using InMemoryBlobCache cache = new(ImmediateSequencer.Instance, new SystemJsonSerializer());
        cache.SetHttpService(service);

        var firstResponse = cache.DownloadUrl(SampleUri, HttpMethod.Get, firstIdentity).WaitForValue();
        var secondResponse = cache.DownloadUrl(SampleUri, HttpMethod.Get, secondIdentity).WaitForValue();
        var requests = service.IssuedRequests;

        using (Assert.Multiple())
        {
            await Assert.That(requests.Count).IsEqualTo(ExpectedAuthorizationRequestCount);
            await Assert.That(requests[0].Headers).IsSameReferenceAs(firstIdentity);
            await Assert.That(requests[1].Headers).IsSameReferenceAs(secondIdentity);
            await Assert.That(firstResponse).IsEquivalentTo(requests[0].ResponsePayload);
            await Assert.That(secondResponse).IsEquivalentTo(requests[1].ResponsePayload);
            await Assert.That(cache.Get(SampleUrl).WaitForError()).IsTypeOf<KeyNotFoundException>();
        }
    }

    /// <summary>A non-GET download told to always fetch never reads or writes the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithFetchAlwaysShouldRefetchOnEveryCall() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUrl, HttpMethod.Put, SampleHeaders, true),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Put,
            expectedHeaders: SampleHeaders);

    /// <summary>A download that states only the fetch-always flag falls back to GET and sends no headers.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithOnlyFetchAlwaysShouldRefetchUsingGet() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequest(
            static (cache, _) => cache.DownloadUrl(SampleUrl, true),
            expectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: null);

    /// <summary>A method-only non-GET URI download sends no headers and never uses the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlUriWithMethodShouldSendNoHeadersAndNotCache() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUri, HttpMethod.Post),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: null);

    /// <summary>A URI download given headers sends them and never uses the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlUriWithHeadersShouldSendThemAndNotCache() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUri, HttpMethod.Get, SampleHeaders),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: SampleHeaders);

    /// <summary>A non-GET URI download told to always fetch never reads or writes the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlUriWithFetchAlwaysShouldRefetchOnEveryCall() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUri, HttpMethod.Put, SampleHeaders, true),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Put,
            expectedHeaders: SampleHeaders);

    /// <summary>A URI download that states only the fetch-always flag falls back to GET and sends no headers.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlUriWithOnlyFetchAlwaysShouldRefetchUsingGet() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequest(
            static (cache, _) => cache.DownloadUrl(SampleUri, true),
            expectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: null);

    /// <summary>A keyed download with only a method sends no headers and stores the response under the caller's key, which then serves the repeat.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyStringWithMethodShouldSendNoHeadersAndCacheUnderTheKey() =>
        DownloadOverloadAssertions.AssertRepeatServedFromCache(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUrl, HttpMethod.Post),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: null);

    /// <summary>A keyed download given headers sends them and stores the response under the caller's key, which then serves the repeat.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyStringWithHeadersShouldSendThemAndCacheUnderTheKey() =>
        DownloadOverloadAssertions.AssertRepeatServedFromCache(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUrl, HttpMethod.Post, SampleHeaders),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>A keyed download told to always fetch bypasses the cached entry on every call and stores the fresh response without an expiration.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyStringWithFetchAlwaysShouldRefetchOnEveryCall() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequest(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUrl, HttpMethod.Put, SampleHeaders, true),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Put,
            expectedHeaders: SampleHeaders);

    /// <summary>A keyed URI download with only a method sends no headers and stores the response under the caller's key, which then serves the repeat.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyUriWithMethodShouldSendNoHeadersAndCacheUnderTheKey() =>
        DownloadOverloadAssertions.AssertRepeatServedFromCache(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUri, HttpMethod.Post),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: null);

    /// <summary>A keyed URI download given headers sends them and stores the response under the caller's key, which then serves the repeat.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyUriWithHeadersShouldSendThemAndCacheUnderTheKey() =>
        DownloadOverloadAssertions.AssertRepeatServedFromCache(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUri, HttpMethod.Post, SampleHeaders),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>A keyed URI download told to always fetch bypasses the cached entry on every call and stores the fresh response without an expiration.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyUriWithFetchAlwaysShouldRefetchOnEveryCall() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequest(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUri, HttpMethod.Put, SampleHeaders, true),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Put,
            expectedHeaders: SampleHeaders);

    /// <summary>A keyed download given only an expiration fetches with GET and stores the response with that expiration.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyStringWithExpirationShouldFetchWithGetAndApplyTheExpiration() =>
        DownloadOverloadAssertions.AssertCachedEntryAlreadyExpired(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUrl, LapsedMoment()),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: null);

    /// <summary>A keyed URI download given only an expiration fetches with GET and stores the response with that expiration.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyUriWithExpirationShouldFetchWithGetAndApplyTheExpiration() =>
        DownloadOverloadAssertions.AssertCachedEntryAlreadyExpired(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUri, LapsedMoment()),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: null);

    /// <summary>A URI download given only an expiration fetches with GET and stores the response under the URL with that expiration.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlUriWithExpirationShouldFetchWithGetAndApplyTheExpiration() =>
        DownloadOverloadAssertions.AssertCachedEntryAlreadyExpired(
            static (cache, _) => cache.DownloadUrl(SampleUri, LapsedMoment()),
            expectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: null);

    /// <summary>A download given only an expiration fetches with GET and stores the response under the URL with that expiration.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithExpirationShouldFetchWithGetAndApplyTheExpiration() =>
        DownloadOverloadAssertions.AssertCachedEntryAlreadyExpired(
            static (cache, _) => cache.DownloadUrl(SampleUrl, LapsedMoment()),
            expectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: null);

    /// <summary>A download given a fetch flag and an expiration fetches with GET and stores the response with that expiration.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithFetchFlagAndExpirationShouldApplyTheExpiration() =>
        DownloadOverloadAssertions.AssertCachedEntryAlreadyExpired(
            static (cache, _) => cache.DownloadUrl(SampleUrl, false, LapsedMoment()),
            expectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: null);

    /// <summary>A keyed download given a fetch flag and an expiration fetches with GET and stores the response under the key with that expiration.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyStringWithFetchFlagAndExpirationShouldApplyTheExpiration() =>
        DownloadOverloadAssertions.AssertCachedEntryAlreadyExpired(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUrl, false, LapsedMoment()),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: null);

    /// <summary>The fullest URL-only string overload forwards its request variant without caching it.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithEveryArgumentShouldForwardThemAll() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUrl, HttpMethod.Post, SampleHeaders, false, LapsedMoment()),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>The fullest keyed string overload forwards the method, headers, fetch flag and expiration it was given.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyStringWithEveryArgumentShouldForwardThemAll() =>
        DownloadOverloadAssertions.AssertCachedEntryAlreadyExpired(
            static (cache, _) => cache.DownloadUrl(ExplicitKey, SampleUrl, HttpMethod.Post, SampleHeaders, false, LapsedMoment()),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>Gets a moment that has already passed, so an entry stored with it is expired on arrival.</summary>
    /// <returns>An expiration in the past.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static DateTimeOffset LapsedMoment() => TimeProvider.System.GetUtcNow().AddMinutes(-LapsedMinutes);
}
