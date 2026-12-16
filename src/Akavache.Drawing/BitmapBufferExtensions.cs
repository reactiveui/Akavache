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

/// <summary>Internal helpers that validate and decode raw image buffers into bitmaps.</summary>
internal static class BitmapBufferExtensions
{
    /// <summary>Largest encoded image accepted by bitmap decoding helpers.</summary>
    internal const int MaximumEncodedImageBytes = 20 * 1024 * 1024;

    /// <summary>Largest single image dimension accepted before bitmap allocation.</summary>
    internal const uint MaximumImageDimension = 16_384;

    /// <summary>Largest decoded pixel count accepted before bitmap allocation.</summary>
    internal const ulong MaximumDecodedPixels = 40_000_000;

    /// <summary>Smallest image buffer accepted by the existing image APIs.</summary>
    internal const int MinimumImageBytes = 64;

    /// <summary>Extension members for <c>byte[]</c>.</summary>
    /// <param name="compressedImage">The encoded image bytes to decode.</param>
    extension(byte[] compressedImage)
    {
        /// <summary>
        /// Decodes <paramref name="compressedImage"/> into an <see cref="IBitmap"/> via the
        /// ambient <see cref="BitmapLoader.Current"/>. Kept as an internal helper so the
        /// bitmap-decode path can be unit-tested in isolation against a mocked loader
        /// without needing a full blob-cache pipeline.
        /// </summary>
        /// <param name="desiredWidth">Optional target width for the decoded bitmap.</param>
        /// <param name="desiredHeight">Optional target height for the decoded bitmap.</param>
        /// <returns>An observable that emits the decoded bitmap or fails with <see cref="IOException"/>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<IBitmap> BytesToImage(float? desiredWidth, float? desiredHeight) =>
            compressedImage.BytesToImage(desiredWidth, desiredHeight, ImageDecodeLimits.Default);

        /// <summary>Decodes the image with the supplied limits before invoking the bitmap loader.</summary>
        /// <param name="desiredWidth">Optional target width for the decoded bitmap.</param>
        /// <param name="desiredHeight">Optional target height for the decoded bitmap.</param>
        /// <param name="limits">The decode limits, or <see langword="null"/> to delegate validation to the bitmap loader.</param>
        /// <returns>An observable that emits the decoded bitmap.</returns>
        internal IObservable<IBitmap> BytesToImage(float? desiredWidth, float? desiredHeight, ImageDecodeLimits? limits) =>
            !ImageHeaderDimensions.IsWithinLimits(compressedImage, limits)
                ? InvalidImage<IBitmap>()
                : Signal.FromAsync(async () =>
                {
#if NETFRAMEWORK
                    using var ms = ReadOnlyMemoryStreamCompat.OpenRead(compressedImage);
#else
                    await using var ms = ReadOnlyMemoryStreamCompat.OpenRead(compressedImage);
#endif
                    var bitmap = await BitmapLoader.Current.Load(ms, desiredWidth, desiredHeight).ConfigureAwait(false);
                    return bitmap ?? throw new IOException("Failed to load the bitmap!");
                });

        /// <summary>Loads a bitmap from raw bytes and returns its dimensions.</summary>
        /// <returns>An observable that emits the image size.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<Size> LoadBitmapSize() =>
            compressedImage.LoadBitmapSize(ImageDecodeLimits.Default);

        /// <summary>Loads a bitmap and reports its dimensions with the supplied decode limits.</summary>
        /// <param name="limits">The decode limits, or <see langword="null"/> to delegate validation to the bitmap loader.</param>
        /// <returns>An observable that emits the image size.</returns>
        internal IObservable<Size> LoadBitmapSize(ImageDecodeLimits? limits) =>
            !ImageHeaderDimensions.IsWithinLimits(compressedImage, limits)
                ? InvalidImage<Size>()
                : Signal.FromAsync(async () =>
                {
#if NETFRAMEWORK
                    using var ms = ReadOnlyMemoryStreamCompat.OpenRead(compressedImage);
#else
                    await using var ms = ReadOnlyMemoryStreamCompat.OpenRead(compressedImage);
#endif
                    var bitmap = await BitmapLoader.Current.Load(ms, null, null).ConfigureAwait(false);
                    return bitmap is not null ? new Size(bitmap.Width, bitmap.Height) : throw new InvalidOperationException("Failed to load image for size detection");
                });
    }

    /// <summary>Extension members for <c>byte[]?</c>.</summary>
    /// <param name="buffer">The image buffer to validate; may be <see langword="null"/>.</param>
    extension(byte[]? buffer)
    {
        /// <summary>Emits the image buffer when its length and dimensions are within the bitmap allocation policy.</summary>
        /// <returns>An observable emitting the buffer, or signalling an error when invalid.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<byte[]> ThrowOnBadImageBuffer() =>
            buffer.ThrowOnBadImageBuffer(ImageDecodeLimits.Default);

        /// <summary>Validates the image against the supplied decode limits.</summary>
        /// <param name="limits">The decode limits, or <see langword="null"/> to apply the original minimum length check.</param>
        /// <returns>An observable that emits the validated buffer.</returns>
        internal IObservable<byte[]> ThrowOnBadImageBuffer(ImageDecodeLimits? limits) =>
            buffer is { Length: >= MinimumImageBytes } && ImageHeaderDimensions.IsWithinLimits(buffer, limits)
                ? Signal.Return(buffer!)
                : InvalidImage<byte[]>();

        /// <summary>
        /// Routes a potentially null byte buffer from a blob cache through the
        /// bad-image guard, emitting a descriptive <c>"Image data is null"</c> error
        /// when the buffer itself is <see langword="null"/>.
        /// </summary>
        /// <returns>An observable emitting <paramref name="buffer"/>, or an error.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal IObservable<byte[]> ThrowOnNullOrBadImageBuffer() =>
            buffer.ThrowOnNullOrBadImageBuffer(ImageDecodeLimits.Default);

        /// <summary>Validates the image and reports missing image data separately.</summary>
        /// <param name="limits">The decode limits, or <see langword="null"/> to apply the original minimum length check.</param>
        /// <returns>An observable that emits the validated buffer.</returns>
        internal IObservable<byte[]> ThrowOnNullOrBadImageBuffer(ImageDecodeLimits? limits) =>
            buffer is null
                ? new ImmediateThrowSignal<byte[]>(new InvalidOperationException("Image data is null"))
                : buffer.ThrowOnBadImageBuffer(limits);
    }

    /// <summary>Creates the existing invalid-image error as an observable.</summary>
    /// <typeparam name="T">The observable value type.</typeparam>
    /// <returns>An observable reporting invalid image data.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static IObservable<T> InvalidImage<T>() =>
        new ImmediateThrowSignal<T>(new InvalidOperationException("Invalid Image"));
}
