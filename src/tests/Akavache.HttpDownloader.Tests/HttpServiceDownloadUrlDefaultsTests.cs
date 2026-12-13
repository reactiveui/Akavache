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
/// Tests for the <see cref="HttpService"/> download overloads that omit arguments and let the service
/// fill them in. Each test pins the request the overload produces and the effect of the value it
/// supplied for the argument the caller left out.
/// </summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[Category("Akavache")]
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Usage",
    "CA2234:Pass System.Uri objects instead of strings",
    Justification = "These tests exist to exercise the string-URL overloads of the public Akavache API. "
        + "Each is paired with a Uri twin, so calling the Uri overload here would delete the only "
        + "coverage the string overloads have.")]
public class HttpServiceDownloadUrlDefaultsTests
{
    /// <summary>An absolute URL whose <see cref="Uri"/> form round-trips to the same text, so the cache key it produces is predictable.</summary>
    private const string SampleUrl = "http://localhost/data";

    /// <summary>The cache key supplied to the overloads that take one.</summary>
    private const string ExplicitKey = "explicit-key";

    /// <summary>How far in the past the expiration-taking overloads are pointed, so the stored entry lapses at once.</summary>
    private const int LapsedMinutes = 1;

    /// <summary>A request body supplied to the <c>MakeWebRequest</c> overloads that take one.</summary>
    private const string RequestBody = "request-body";

    /// <summary>A retry count a caller states explicitly, to show it survives the forward untouched.</summary>
    private const int StatedRetryCount = 5;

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
            static (cache, service) => service.DownloadUrl(cache, SampleUrl, HttpMethod.Post),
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
            static (cache, service) => service.DownloadUrl(cache, SampleUrl, HttpMethod.Get, SampleHeaders),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: SampleHeaders);

    /// <summary>A non-GET download told to always fetch never reads or writes the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithFetchAlwaysShouldRefetchOnEveryCall() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, service) => service.DownloadUrl(cache, SampleUrl, HttpMethod.Put, SampleHeaders, true),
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
            static (cache, service) => service.DownloadUrl(cache, SampleUrl, true),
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
            static (cache, service) => service.DownloadUrl(cache, SampleUri, HttpMethod.Post),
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
            static (cache, service) => service.DownloadUrl(cache, SampleUri, HttpMethod.Get, SampleHeaders),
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
            static (cache, service) => service.DownloadUrl(cache, SampleUri, HttpMethod.Put, SampleHeaders, true),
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
            static (cache, service) => service.DownloadUrl(cache, SampleUri, true),
            expectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Get,
            expectedHeaders: null);

    /// <summary>A keyed download given headers sends them and stores the response under the caller's key, which then serves the repeat.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyStringWithHeadersShouldSendThemAndCacheUnderTheKey() =>
        DownloadOverloadAssertions.AssertRepeatServedFromCache(
            static (cache, service) => service.DownloadUrl(cache, ExplicitKey, SampleUrl, HttpMethod.Post, SampleHeaders),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>A keyed URI download with only a method sends no headers and stores the response under the caller's key, which then serves the repeat.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyUriWithMethodShouldSendNoHeadersAndCacheUnderTheKey() =>
        DownloadOverloadAssertions.AssertRepeatServedFromCache(
            static (cache, service) => service.DownloadUrl(cache, ExplicitKey, SampleUri, HttpMethod.Post),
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
            static (cache, service) => service.DownloadUrl(cache, ExplicitKey, SampleUri, HttpMethod.Post, SampleHeaders),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>A request made with only a URI and method carries no headers or body, and takes the service-wide retry count and timeout.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MakeWebRequestWithUriAndMethodShouldUseTheServiceRetryCountAndTimeout()
    {
        using RecordingHttpService service = new();

        var response = service.MakeWebRequest(SampleUri, HttpMethod.Get).WaitForValue();

        await Assert.That(service.IssuedRequests.Count).IsEqualTo(1);
        var issued = service.IssuedRequests[0];
        using (Assert.Multiple())
        {
            await Assert.That(response).IsNotNull();
            await Assert.That(issued.Uri).IsEqualTo(SampleUri);
            await Assert.That(issued.Method).IsEqualTo(HttpMethod.Get);
            await Assert.That(issued.Headers).IsNull();
            await Assert.That(issued.Content).IsNull();
            await Assert.That(issued.Retries).IsEqualTo(HttpService.DefaultRetryCount);
            await Assert.That(issued.Timeout).IsNull();
        }
    }

    /// <summary>A request made with headers and a body carries both, and takes the service-wide retry count and timeout.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MakeWebRequestWithContentShouldUseTheServiceRetryCountAndTimeout()
    {
        using RecordingHttpService service = new();

        var response = service.MakeWebRequest(SampleUri, HttpMethod.Post, SampleHeaders, RequestBody).WaitForValue();

        await Assert.That(service.IssuedRequests.Count).IsEqualTo(1);
        var issued = service.IssuedRequests[0];
        using (Assert.Multiple())
        {
            await Assert.That(response).IsNotNull();
            await Assert.That(issued.Method).IsEqualTo(HttpMethod.Post);
            await Assert.That(issued.Headers).IsSameReferenceAs(SampleHeaders);
            await Assert.That(issued.Content).IsEqualTo(RequestBody);
            await Assert.That(issued.Retries).IsEqualTo(HttpService.DefaultRetryCount);
            await Assert.That(issued.Timeout).IsNull();
        }
    }

    /// <summary>A request that states its own retry count keeps it, and still takes the service-wide timeout.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task MakeWebRequestWithRetriesShouldKeepThemAndUseTheServiceTimeout()
    {
        using RecordingHttpService service = new();

        var response = service
            .MakeWebRequest(SampleUri, HttpMethod.Put, SampleHeaders, RequestBody, StatedRetryCount)
            .WaitForValue();

        await Assert.That(service.IssuedRequests.Count).IsEqualTo(1);
        var issued = service.IssuedRequests[0];
        using (Assert.Multiple())
        {
            await Assert.That(response).IsNotNull();
            await Assert.That(issued.Method).IsEqualTo(HttpMethod.Put);
            await Assert.That(issued.Content).IsEqualTo(RequestBody);
            await Assert.That(issued.Retries).IsEqualTo(StatedRetryCount);
            await Assert.That(issued.Timeout).IsNull();
        }
    }

    /// <summary>The fullest URL-only string overload forwards its request variant without caching it.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithEveryArgumentShouldForwardThemAll() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, service) => service.DownloadUrl(cache, SampleUrl, HttpMethod.Post, SampleHeaders, false, LapsedMoment()),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>A keyed download with only a method sends no headers and stores the response under the caller's key, which then serves the repeat.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyStringWithMethodShouldSendNoHeadersAndCacheUnderTheKey() =>
        DownloadOverloadAssertions.AssertRepeatServedFromCache(
            static (cache, service) => service.DownloadUrl(cache, ExplicitKey, SampleUrl, HttpMethod.Post),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: null);

    /// <summary>The fullest keyed string overload forwards the method, headers, fetch flag and expiration it was given.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlKeyStringWithEveryArgumentShouldForwardThemAll() =>
        DownloadOverloadAssertions.AssertCachedEntryAlreadyExpired(
            static (cache, service) => service.DownloadUrl(cache, ExplicitKey, SampleUrl, HttpMethod.Post, SampleHeaders, false, LapsedMoment()),
            expectedKey: ExplicitKey,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>Gets a moment that has already passed, so an entry stored with it is expired on arrival.</summary>
    /// <returns>An expiration in the past.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static DateTimeOffset LapsedMoment() => TimeProvider.System.GetUtcNow().AddMinutes(-LapsedMinutes);
}
