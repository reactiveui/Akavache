// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for image header recognition.</summary>
public class ImageExtensionsTests
{
    /// <summary>Maximum generated trailing data.</summary>
    private const int MaxSuffixLength = 24;

    /// <summary>Smallest buffer accepted by the header detector.</summary>
    private const int MinImageHeaderLength = 4;

    /// <summary>Offset of the WebP format tag in a RIFF header.</summary>
    private const int WebPFormatOffset = 8;

    /// <summary>Header recognition agrees with a byte prefix model for all supported formats.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task ImageDetectionShouldMatchTheHeaderModel() =>
        Gen.Select(Gen.OneOf(string.Empty, "\u0089PNG", "\u00ff\u00d8\u00ff", "GIF", "BM", "RIFF1234WEBP", "RIFF1234WEXX"), Gen.Byte.Array[0, MaxSuffixLength])
            .SampleAsync(async static parts =>
            {
                byte[] data = [.. System.Text.Encoding.Latin1.GetBytes(parts.Item1), .. parts.Item2];
                var header = System.Text.Encoding.Latin1.GetString(data);
                var webp = header.StartsWith("RIFF", StringComparison.Ordinal) && header.Length >= WebPFormatOffset + MinImageHeaderLength
                    && header.AsSpan(WebPFormatOffset).StartsWith("WEBP", StringComparison.Ordinal);
                var expected = header.Length >= MinImageHeaderLength
                    && (webp || header.StartsWith("\u0089PNG", StringComparison.Ordinal)
                        || header.StartsWith("\u00ff\u00d8\u00ff", StringComparison.Ordinal)
                        || header.StartsWith("GIF", StringComparison.Ordinal) || header.StartsWith("BM", StringComparison.Ordinal));

                await Assert.That(data.IsWebP()).IsEqualTo(webp);
                await Assert.That(data.IsValidImageFormat()).IsEqualTo(expected);
            });
}
