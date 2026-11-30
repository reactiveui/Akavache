// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for download expiry with a controlled clock.</summary>
public partial class RelativeTimeDownloadExtensionsTests
{
    /// <summary>A downloaded entry expires at scheduler time plus the supplied interval.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task RelativeDownloadShouldExpireAtTheSchedulerDeadline() =>
        Gen.Int[1, int.MaxValue].SampleAsync(async static ticks =>
        {
            var clock = new BlobCacheModelClock(new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
            using var cache = new InMemoryBlobCache(clock.CreateSequencer(), new SystemJsonSerializer());
            using var service = new HttpService.FastHttpService();
            using var defaultClient = service.HttpClient;
            service.HttpClient = new(new HttpServiceTests.PropertyResponseHandler([1], success: true));
            cache.SetHttpService(service);
            var observer = RecordingObserver<byte[]>.Attach(cache.DownloadUrl(SampleUri, HttpMethod.Get, TimeSpan.FromTicks(ticks)));
            await Assert.That(await observer.Completion).IsNull();
            await Assert.That(observer.Items.Single().Single()).IsEqualTo((byte)1);

            clock.Advance(TimeSpan.FromTicks(ticks - 1));
            await Assert.That(await RecordingObserver<string>.CollectAsync(cache.GetAllKeys())).IsEquivalentTo([SampleUrl]);
            clock.Advance(TimeSpan.FromTicks(1));
            await Assert.That(await RecordingObserver<string>.CollectAsync(cache.GetAllKeys())).IsEmpty();
        });
}
