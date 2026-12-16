// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for image cache maintenance.</summary>
public partial class ImageCacheExtensionsTests
{
    /// <summary>Upper bound on generated image keys.</summary>
    private const int MaxImageKeys = 12;

    /// <summary>Enough bytes to pass the buffer guard when a loader is supplied by the test.</summary>
    private static readonly byte[] PropertyImageBytes = CreatePngImageBytes(BitmapBufferExtensions.MinimumImageBytes);

    /// <summary>Clearing images removes exactly the selected keys and completes once.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task ClearShouldRemoveOnlyMatchingKeys() =>
        Gen.Bool.Array[0, MaxImageKeys].SampleAsync(async static values =>
        {
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            var keys = values.Select(static (remove, index) => remove ? $"remove:{index}" : $"keep:{index}").ToList();
            var pairs = keys.Select(static key => KeyValuePair.Create(key, PropertyImageBytes)).ToList();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert(pairs))).IsNull();

            var cleared = RecordingObserver<RxVoid>.Attach(cache.ClearImageCache(static key => key.StartsWith("remove:", StringComparison.Ordinal)));
            await Assert.That(await cleared.Completion).IsNull();
            await Assert.That(cleared.Items.Single()).IsEqualTo(RxVoid.Default);
            await Assert.That(cleared.TerminalCount).IsEqualTo(1);
            var remaining = await RecordingObserver<string>.CollectAsync(cache.GetAllKeys());
            await Assert.That(remaining).IsEquivalentTo(keys.Where(static key => key.StartsWith("keep:", StringComparison.Ordinal)));
        });

    /// <summary>Malformed URLs do not prevent later valid URLs from being cached.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task PreloadShouldSkipMalformedUrls() =>
        Gen.Select(Gen.Int[1, MaxImageKeys], Gen.OneOf(string.Empty, " ", "relative", "not a URI"))
            .SampleAsync(async static sample =>
            {
                using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
                using var service = new PreloadHttpService();
                cache.SetHttpService(service);
                var valid = Enumerable.Range(0, sample.Item1).Select(static index => $"https://example.test/{index}").ToArray();
                var observer = RecordingObserver<RxVoid>.Attach(cache.PreloadImagesFromUrls([sample.Item2, .. valid]));

                await Assert.That(await observer.Completion).IsNull();
                await Assert.That(observer.Items.Single()).IsEqualTo(RxVoid.Default);
                await Assert.That(await RecordingObserver<string>.CollectAsync(cache.GetAllKeys())).IsEquivalentTo(valid);
            });

    /// <summary>Bulk image loading returns only supplied keys that contain usable image data.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task LoadImagesShouldReturnOnlyDecodableKeys() =>
        Gen.Int[0, 2].Array[1, MaxImageKeys].SampleAsync(
            AssertDecodableKeysAsync,
            threads: 1);

    /// <summary>Creates missing, undersized and decodable entries and checks the emitted keys.</summary>
    /// <param name="kinds">Kind of entry for each generated key.</param>
    /// <returns>A task.</returns>
    private static async Task AssertDecodableKeysAsync(int[] kinds)
    {
        using var restorer = new LoaderRestorer(GetCurrentBitmapLoader());
        SetupMockBitmapLoader();
        using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
        List<string> expected = [];
        var keys = new string[kinds.Length];
        for (var index = 0; index < kinds.Length; index++)
        {
            var key = $"image:{index}";
            keys[index] = key;
            if (kinds[index] == 0)
            {
                continue;
            }

            var usable = kinds[index] == 1;
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert(key, usable ? PropertyImageBytes : []))).IsNull();
            if (usable)
            {
                expected.Add(key);
            }
        }

        var result = await RecordingObserver<KeyValuePair<string, Splat.IBitmap>>.CollectAsync(cache.LoadImages(keys));
        foreach (var pair in result)
        {
            pair.Value.Dispose();
        }

        await Assert.That(result.Select(static pair => pair.Key)).IsEquivalentTo(expected);
    }

    /// <summary>Supplies image bytes without making an HTTP request.</summary>
    private sealed class PreloadHttpService : HttpService
    {
        /// <inheritdoc/>
        protected internal override IObservable<HttpResponseMessage> MakeWebRequest(Uri uri, HttpMethod method, IEnumerable<KeyValuePair<string, string>>? headers) =>
            Signal.Return(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(PropertyImageBytes) });
    }
}
