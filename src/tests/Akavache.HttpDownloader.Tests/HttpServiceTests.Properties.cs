// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for HTTP request building, status handling and cache policy.</summary>
public partial class HttpServiceTests
{
    /// <summary>Maximum generated body length.</summary>
    private const int MaxResponseLength = 32;

    /// <summary>HTTP status range used by the test.</summary>
    private static readonly Gen<int> StatusGen =
        Gen.OneOf(Gen.Int[100, 599], Gen.OneOf(199, 200, 299, 300));

    /// <summary>Valid extension headers are copied without value parsing; malformed names are ignored.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task RequestShouldKeepValidHeaderNames() =>
        Gen.Select(Gen.Char['a', 'z'].Array[1, MaxResponseLength], Gen.String.AlphaNumeric, Gen.OneOf("bad name", "bad:name", "bad\rname"))
            .SampleAsync(async static parts =>
            {
                var (letters, value, invalidName) = parts;
                var name = $"X-{new string(letters)}";
                using var request = HttpService.CreateWebRequest(new(SampleUrl), HttpMethod.Get, [new(name, value), new(invalidName, value)]);

                await Assert.That(request.Headers.GetValues(name).Single()).IsEqualTo(value);
                await Assert.That(request.Headers.Count()).IsEqualTo(1);
            });

    /// <summary>Successful statuses return the exact body and all other statuses return an HTTP error.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task ResponseShouldMatchStatusAndBody() =>
        Gen.Select(StatusGen, Gen.Byte.Array[0, MaxResponseLength]).SampleAsync(async static parts =>
        {
            var (status, body) = parts;
            using var response = new HttpResponseMessage((System.Net.HttpStatusCode)status) { Content = new ByteArrayContent(body) };
            var observer = RecordingObserver<byte[]>.Attach(HttpService.ProcessWebResponse(response, new Uri(SampleUrl), null));
            var error = await observer.Completion;
            if (status is >= (int)System.Net.HttpStatusCode.OK and < (int)System.Net.HttpStatusCode.MultipleChoices)
            {
                await Assert.That(error).IsNull();
                await Assert.That(observer.Items.Single().SequenceEqual(body)).IsTrue();
            }
            else
            {
                await Assert.That(error).IsTypeOf<HttpRequestException>();
                await Assert.That(error!.Message).Contains(SampleUrl);
                await Assert.That(observer.Items).IsEmpty();
            }
        });

    /// <summary>Download only contacts the handler on a miss or forced fetch and caches only success.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task DownloadShouldFollowTheCachePolicy() =>
        Gen.Select(Gen.Bool, Gen.Bool, Gen.Bool, Gen.Byte.Array[0, MaxResponseLength]).SampleAsync(async static parts =>
        {
            var (cached, refresh, success, body) = parts;
            var uri = new Uri(SampleUrl);
            var key = uri.OriginalString;
            var previous = new byte[] { 1 };
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            using var service = new HttpService.FastHttpService();
            using var defaultClient = service.HttpClient;
            var handler = new PropertyResponseHandler(body, success);
            service.HttpClient = new(handler);
            if (cached)
            {
                await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert(key, previous))).IsNull();
            }

            var source = service.DownloadUrl(cache, key, uri, refresh);
            var result = RecordingObserver<byte[]>.Attach(source);
            var error = await result.Completion;
            var usedCache = cached && !refresh;
            await Assert.That(handler.CallCount).IsEqualTo(usedCache ? 0 : 1);
            if (usedCache || success)
            {
                var expected = usedCache ? previous : body;
                await Assert.That(error).IsNull();
                await Assert.That(result.Items.Single().SequenceEqual(expected)).IsTrue();
                var stored = await RecordingObserver<byte[]?>.CollectAsync(cache.Get(key));
                await Assert.That(stored.Single()!.SequenceEqual(expected)).IsTrue();
            }
            else
            {
                await Assert.That(error).IsTypeOf<HttpRequestException>();
                var keys = await RecordingObserver<string>.CollectAsync(cache.GetAllKeys());
                await Assert.That(keys.Contains(key)).IsEqualTo(cached);
                if (cached)
                {
                    var stored = await RecordingObserver<byte[]?>.CollectAsync(cache.Get(key));
                    await Assert.That(stored.Single()!.SequenceEqual(previous)).IsTrue();
                }
            }
        });

    /// <summary>Returns one generated response without opening a network connection.</summary>
    /// <param name="body">Body to return.</param>
    /// <param name="success">Whether the response is successful.</param>
    internal sealed class PropertyResponseHandler(byte[] body, bool success) : HttpMessageHandler
    {
        /// <summary>Gets the number of requests served.</summary>
        internal int CallCount { get; private set; }

        /// <inheritdoc/>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            return Task.FromResult(new HttpResponseMessage(success ? System.Net.HttpStatusCode.OK : System.Net.HttpStatusCode.BadRequest) { Content = new ByteArrayContent(body) });
        }
    }
}
