// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Drawing;
#else
namespace Akavache.Drawing;
#endif

/// <summary>Configures the limits applied before an encoded image is passed to the bitmap loader.</summary>
[System.Diagnostics.DebuggerDisplay("Bytes = {MaximumEncodedBytes}, Dimension = {MaximumDimension}, Pixels = {MaximumPixels}")]
public sealed class ImageDecodeLimits
{
    /// <summary>Gets the maximum encoded size in bytes. The default is 20 MiB.</summary>
    public int MaximumEncodedBytes { get; init; } = BitmapBufferExtensions.MaximumEncodedImageBytes;

    /// <summary>Gets the maximum width or height declared by the image header. The default is 16,384.</summary>
    public uint MaximumDimension { get; init; } = BitmapBufferExtensions.MaximumImageDimension;

    /// <summary>Gets the maximum number of pixels declared by the image header. The default is 40 million.</summary>
    public ulong MaximumPixels { get; init; } = BitmapBufferExtensions.MaximumDecodedPixels;

    /// <summary>Gets the default limits for caches without a custom policy.</summary>
    internal static ImageDecodeLimits Default { get; } = new();
}
