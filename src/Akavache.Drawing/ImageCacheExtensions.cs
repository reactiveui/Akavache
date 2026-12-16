// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Splat;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Drawing;
#else
namespace Akavache.Drawing;
#endif

/// <summary>Advanced image caching and manipulation extensions.</summary>
public static class ImageCacheExtensions
{
    /// <summary>Per-cache decode settings that do not extend the lifetime of the cache.</summary>
    private static readonly ConditionalWeakTable<IBlobCache, DecodePolicy> DecodePolicies = new();

    /// <summary>Extension members for <c>IBlobCache</c>.</summary>
    /// <param name="blobCache">The blob cache to load images from.</param>
    extension(IBlobCache blobCache)
    {
        /// <summary>Sets the limits for bitmap loads from this cache, including URL loads, fallback images, and size queries.</summary>
        /// <param name="limits">The decode limits, or <see langword="null"/> to restore legacy decoding. Pass a new <see cref="ImageDecodeLimits"/> to restore the defaults.</param>
        public void SetImageDecodeLimits(ImageDecodeLimits? limits)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            DecodePolicies.GetValue(blobCache, static _ => new()).Limits = limits;
        }

        /// <summary>Load multiple images from the cache with specified keys.</summary>
        /// <param name="keys">The keys to look up in the cache.</param>
        /// <returns>An observable sequence of key-bitmap pairs.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<KeyValuePair<string, IBitmap>> LoadImages(IEnumerable<string> keys) =>
            blobCache.LoadImages(keys, (float?)null, (float?)null);

        /// <summary>Load multiple images from the cache with specified keys.</summary>
        /// <param name="keys">The keys to look up in the cache.</param>
        /// <param name="desiredWidth">Optional desired width for all images.</param>
        /// <returns>An observable sequence of key-bitmap pairs.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<KeyValuePair<string, IBitmap>> LoadImages(IEnumerable<string> keys, float? desiredWidth) =>
            blobCache.LoadImages(keys, desiredWidth, (float?)null);

        /// <summary>Load multiple images from the cache with specified keys.</summary>
        /// <param name="keys">The keys to look up in the cache.</param>
        /// <param name="desiredWidth">Optional desired width for all images.</param>
        /// <param name="desiredHeight">Optional desired height for all images.</param>
        /// <returns>An observable sequence of key-bitmap pairs.</returns>
        public IObservable<KeyValuePair<string, IBitmap>> LoadImages(IEnumerable<string> keys, float? desiredWidth, float? desiredHeight)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);

            return keys.ToObservable()
                .SelectMany(key => blobCache.LoadImage(key, desiredWidth, desiredHeight)
                    .Select(bitmap => new KeyValuePair<string, IBitmap>(key, bitmap))
                    .Catch<KeyValuePair<string, IBitmap>, Exception>(static _ => ImmutableEmptySignal<KeyValuePair<string, IBitmap>>.Instance));
        }

        /// <summary>Preload and cache images from multiple URLs.</summary>
        /// <param name="urls">The URLs to download and cache.</param>
        /// <returns>An observable that completes when all images are cached.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxVoid> PreloadImagesFromUrls(IEnumerable<string> urls) =>
            blobCache.PreloadImagesFromUrls(urls, (DateTimeOffset?)null);

        /// <summary>Preload and cache images from multiple URLs.</summary>
        /// <param name="urls">The URLs to download and cache.</param>
        /// <param name="absoluteExpiration">Optional expiration date for cached images.</param>
        /// <returns>An observable that completes when all images are cached.</returns>
        public IObservable<RxVoid> PreloadImagesFromUrls(IEnumerable<string> urls, DateTimeOffset? absoluteExpiration)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);

            // Parse each URL inside its own observable so a bad URL does not stop the batch.
            return urls.ToObservable()
                .SelectMany(url => Signal.Defer(() => blobCache.DownloadUrl(new Uri(url), absoluteExpiration: absoluteExpiration))
                    .Catch<byte[], Exception>(static _ => ImmutableEmptySignal<byte[]>.Instance))
                .SelectUnit()
                .IgnoreElements()
                .Concat(ImmutableReturnRxVoidSignal.Instance);
        }

        /// <summary>Load an image with automatic fallback to a default image if loading fails.</summary>
        /// <param name="key">The key to look up in the cache.</param>
        /// <param name="fallbackImageBytes">Default image bytes to use if loading fails.</param>
        /// <returns>The loaded image or the fallback image.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IBitmap> LoadImageWithFallback(string key, byte[] fallbackImageBytes) =>
            blobCache.LoadImageWithFallback(key, fallbackImageBytes, (float?)null, (float?)null);

        /// <summary>Load an image with automatic fallback to a default image if loading fails.</summary>
        /// <param name="key">The key to look up in the cache.</param>
        /// <param name="fallbackImageBytes">Default image bytes to use if loading fails.</param>
        /// <param name="desiredWidth">Optional desired width.</param>
        /// <returns>The loaded image or the fallback image.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IBitmap> LoadImageWithFallback(string key, byte[] fallbackImageBytes, float? desiredWidth) =>
            blobCache.LoadImageWithFallback(key, fallbackImageBytes, desiredWidth, (float?)null);

        /// <summary>Load an image with automatic fallback to a default image if loading fails.</summary>
        /// <param name="key">The key to look up in the cache.</param>
        /// <param name="fallbackImageBytes">Default image bytes to use if loading fails.</param>
        /// <param name="desiredWidth">Optional desired width.</param>
        /// <param name="desiredHeight">Optional desired height.</param>
        /// <returns>The loaded image or the fallback image.</returns>
        public IObservable<IBitmap> LoadImageWithFallback(string key, byte[] fallbackImageBytes, float? desiredWidth, float? desiredHeight)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            ArgumentExceptionHelper.ThrowIfNull(fallbackImageBytes);

            return blobCache.LoadImage(key, desiredWidth, desiredHeight)
                .Catch<IBitmap, Exception>(_ => fallbackImageBytes.BytesToImage(desiredWidth, desiredHeight, blobCache.GetImageDecodeLimits()));
        }

        /// <summary>Load an image from URL with automatic fallback to a default image if loading fails.</summary>
        /// <param name="url">The URL to download.</param>
        /// <param name="fallbackImageBytes">Default image bytes to use if loading fails.</param>
        /// <returns>The loaded image or the fallback image.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IBitmap> LoadImageFromUrlWithFallback(string url, byte[] fallbackImageBytes) =>
            blobCache.LoadImageFromUrlWithFallback(url, fallbackImageBytes, false, (float?)null, (float?)null, (DateTimeOffset?)null);

        /// <summary>Load an image from URL with automatic fallback to a default image if loading fails.</summary>
        /// <param name="url">The URL to download.</param>
        /// <param name="fallbackImageBytes">Default image bytes to use if loading fails.</param>
        /// <param name="fetchAlways">If we should always fetch the image from the URL.</param>
        /// <returns>The loaded image or the fallback image.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IBitmap> LoadImageFromUrlWithFallback(string url, byte[] fallbackImageBytes, bool fetchAlways) =>
            blobCache.LoadImageFromUrlWithFallback(url, fallbackImageBytes, fetchAlways, (float?)null, (float?)null, (DateTimeOffset?)null);

        /// <summary>Load an image from URL with automatic fallback to a default image if loading fails.</summary>
        /// <param name="url">The URL to download.</param>
        /// <param name="fallbackImageBytes">Default image bytes to use if loading fails.</param>
        /// <param name="fetchAlways">If we should always fetch the image from the URL.</param>
        /// <param name="desiredWidth">Optional desired width.</param>
        /// <returns>The loaded image or the fallback image.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IBitmap> LoadImageFromUrlWithFallback(string url, byte[] fallbackImageBytes, bool fetchAlways, float? desiredWidth) =>
            blobCache.LoadImageFromUrlWithFallback(url, fallbackImageBytes, fetchAlways, desiredWidth, (float?)null, (DateTimeOffset?)null);

        /// <summary>Load an image from URL with automatic fallback to a default image if loading fails.</summary>
        /// <param name="url">The URL to download.</param>
        /// <param name="fallbackImageBytes">Default image bytes to use if loading fails.</param>
        /// <param name="fetchAlways">If we should always fetch the image from the URL.</param>
        /// <param name="desiredWidth">Optional desired width.</param>
        /// <param name="desiredHeight">Optional desired height.</param>
        /// <returns>The loaded image or the fallback image.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<IBitmap> LoadImageFromUrlWithFallback(string url, byte[] fallbackImageBytes, bool fetchAlways, float? desiredWidth, float? desiredHeight) =>
            blobCache.LoadImageFromUrlWithFallback(url, fallbackImageBytes, fetchAlways, desiredWidth, desiredHeight, (DateTimeOffset?)null);

        /// <summary>Load an image from URL with automatic fallback to a default image if loading fails.</summary>
        /// <param name="url">The URL to download.</param>
        /// <param name="fallbackImageBytes">Default image bytes to use if loading fails.</param>
        /// <param name="fetchAlways">If we should always fetch the image from the URL.</param>
        /// <param name="desiredWidth">Optional desired width.</param>
        /// <param name="desiredHeight">Optional desired height.</param>
        /// <param name="absoluteExpiration">Optional expiration date.</param>
        /// <returns>The loaded image or the fallback image.</returns>
        public IObservable<IBitmap> LoadImageFromUrlWithFallback(string url, byte[] fallbackImageBytes, bool fetchAlways, float? desiredWidth, float? desiredHeight, DateTimeOffset? absoluteExpiration)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            ArgumentExceptionHelper.ThrowIfNull(fallbackImageBytes);

            return blobCache.LoadImageFromStringUrl(url, fetchAlways, desiredWidth, desiredHeight, absoluteExpiration)
                .Catch<IBitmap, Exception>(_ => fallbackImageBytes.BytesToImage(desiredWidth, desiredHeight, blobCache.GetImageDecodeLimits()));
        }

        /// <summary>Create a thumbnail version of an image and cache it separately.</summary>
        /// <param name="sourceKey">The key of the source image.</param>
        /// <param name="thumbnailKey">The key to store the thumbnail under.</param>
        /// <param name="thumbnailWidth">The desired thumbnail width.</param>
        /// <param name="thumbnailHeight">The desired thumbnail height.</param>
        /// <returns>An observable that completes when the thumbnail is created and cached.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxVoid> CreateAndCacheThumbnail(string sourceKey, string thumbnailKey, float thumbnailWidth, float thumbnailHeight) =>
            blobCache.CreateAndCacheThumbnail(sourceKey, thumbnailKey, thumbnailWidth, thumbnailHeight, (DateTimeOffset?)null);

        /// <summary>Create a thumbnail version of an image and cache it separately.</summary>
        /// <param name="sourceKey">The key of the source image.</param>
        /// <param name="thumbnailKey">The key to store the thumbnail under.</param>
        /// <param name="thumbnailWidth">The desired thumbnail width.</param>
        /// <param name="thumbnailHeight">The desired thumbnail height.</param>
        /// <param name="absoluteExpiration">Optional expiration date for the thumbnail.</param>
        /// <returns>An observable that completes when the thumbnail is created and cached.</returns>
        public IObservable<RxVoid> CreateAndCacheThumbnail(string sourceKey, string thumbnailKey, float thumbnailWidth, float thumbnailHeight, DateTimeOffset? absoluteExpiration)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);

            return blobCache.LoadImage(sourceKey, thumbnailWidth, thumbnailHeight)
                .SelectMany(thumbnail => blobCache.SaveImage(thumbnailKey, thumbnail, absoluteExpiration));
        }

        /// <summary>Get the size information of a cached image without fully loading it.</summary>
        /// <param name="key">The key of the image.</param>
        /// <returns>An observable containing the image size information.</returns>
        public IObservable<Size> GetImageSize(string key)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);

            var limits = blobCache.GetImageDecodeLimits();
            return blobCache.Get(key)
                .SelectMany(bytes => bytes.ThrowOnNullOrBadImageBuffer(limits))
                .SelectMany(bytes => bytes.LoadBitmapSize(limits));
        }

        /// <summary>Clear all cached images that match a specific pattern.</summary>
        /// <param name="keyPattern">A function to determine if a key should be invalidated.</param>
        /// <returns>An observable that completes when all matching images are cleared.</returns>
        public IObservable<RxVoid> ClearImageCache(Func<string, bool> keyPattern)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            ArgumentExceptionHelper.ThrowIfNull(keyPattern);

            return blobCache.GetAllKeys()
                .Where(keyPattern)
                .SelectMany(blobCache.Invalidate)
                .IgnoreElements()
                .Concat(ImmutableReturnRxVoidSignal.Instance);
        }

        /// <summary>Gets the decode limits for this cache.</summary>
        /// <returns>The configured limits, or <see langword="null"/> when disabled.</returns>
        internal ImageDecodeLimits? GetImageDecodeLimits() =>
            DecodePolicies.TryGetValue(blobCache, out var policy) ? policy.Limits : ImageDecodeLimits.Default;
    }

    /// <summary>Holds the current decode limits, including an explicit opt-out.</summary>
    private sealed class DecodePolicy
    {
        /// <summary>Gets or sets the limits with visibility across concurrent loads.</summary>
        internal ImageDecodeLimits? Limits
        {
            get => Volatile.Read(ref field);
            set => Volatile.Write(ref field, value);
        } = ImageDecodeLimits.Default;
    }
}
