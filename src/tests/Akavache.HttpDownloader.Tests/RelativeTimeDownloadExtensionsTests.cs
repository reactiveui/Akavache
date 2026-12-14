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
/// Tests for the <see cref="RelativeTimeDownloadExtensions"/> overloads that take request variants.
/// Each test pins the forwarded request and verifies that it does not enter the URL-only cache.
/// </summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[Category("Akavache")]
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Usage",
    "CA2234:Pass System.Uri objects instead of strings",
    Justification = "These tests exist to exercise the string-URL overloads of the public Akavache API. "
        + "Each is paired with a Uri twin, so calling the Uri overload here would delete the only "
        + "coverage the string overloads have.")]
public partial class RelativeTimeDownloadExtensionsTests
{
    /// <summary>An absolute URL whose <see cref="Uri"/> form round-trips to the same text, so the cache key it produces is predictable.</summary>
    private const string SampleUrl = "http://localhost/data";

    /// <summary>How long from now a response stays valid when a test needs the entry to survive.</summary>
    private const int LivingHours = 1;

    /// <summary>How far in the past a response's expiration lands when a test needs the entry to lapse at once.</summary>
    private const int LapsedMinutes = -1;

    /// <summary>The <see cref="Uri"/> form of <see cref="SampleUrl"/>.</summary>
    private static readonly Uri SampleUri = new(SampleUrl);

    /// <summary>An identity-bearing header collection whose value must never select a shared URL-only cache entry.</summary>
    private static readonly KeyValuePair<string, string>[] SampleHeaders = [new("Authorization", "Bearer test-token")];

    /// <summary>A string download given a request variant sends it without using the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithHeadersShouldSendThemAndNotCache() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUrl, HttpMethod.Post, TimeSpan.FromHours(LivingHours), SampleHeaders),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>An elapsed expiration does not cause a request variant to enter the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithElapsedTimeSpanShouldNotCache() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUrl, HttpMethod.Post, TimeSpan.FromMinutes(LapsedMinutes), SampleHeaders),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>A download that states every argument forwards them without using the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlStringWithFetchFlagShouldRefetchOnEveryCall() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUrl, HttpMethod.Post, TimeSpan.FromHours(LivingHours), SampleHeaders, true),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>A URI download given a request variant sends it without using the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlUriWithHeadersShouldSendThemAndNotCache() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUri, HttpMethod.Post, TimeSpan.FromHours(LivingHours), SampleHeaders),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);

    /// <summary>An elapsed expiration does not cause a URI request variant to enter the URL-only cache.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task DownloadUrlUriWithElapsedTimeSpanShouldNotCache() =>
        DownloadOverloadAssertions.AssertEveryCallIssuesRequestWithoutCaching(
            static (cache, _) => cache.DownloadUrl(SampleUri, HttpMethod.Post, TimeSpan.FromMinutes(LapsedMinutes), SampleHeaders),
            unexpectedKey: SampleUrl,
            expectedUri: SampleUri,
            expectedMethod: HttpMethod.Post,
            expectedHeaders: SampleHeaders);
}
