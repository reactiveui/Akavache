// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for the Drawing buffer guards.</summary>
public class BitmapBufferExtensionsTests
{
    /// <summary>Largest generated buffer.</summary>
    private const int MaximumBuffer = 128;

    /// <summary>Gets the GIF89a header and dimensions for a one-pixel image.</summary>
    private static ReadOnlySpan<byte> BoundedGifHeader => [(byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a', 1, 0, 1, 0];

    /// <summary>Only buffers with sufficient length and a supported header pass through unchanged.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BitmapGuardsShouldRequireMinimumLengthAndValidHeader() =>
        Gen.Select(Gen.Byte.Array[0, MaximumBuffer].Null(), Gen.Bool).SampleAsync(async static parts =>
        {
            var (buffer, hasValidHeader) = parts;
            if (buffer is not null)
            {
                if (hasValidHeader && buffer.Length >= BoundedGifHeader.Length)
                {
                    BoundedGifHeader.CopyTo(buffer);
                }
                else if (buffer.Length > 0)
                {
                    buffer[0] = 0;
                }
            }

            var first = RecordingObserver<byte[]>.Attach(BitmapBufferExtensions.ThrowOnBadImageBuffer(buffer));
            var second = RecordingObserver<byte[]>.Attach(BitmapBufferExtensions.ThrowOnNullOrBadImageBuffer(buffer));
            var invalid = buffer is null || buffer.Length < BitmapBufferExtensions.MinimumImageBytes || !hasValidHeader;
            await Assert.That(await first.Completion is InvalidOperationException).IsEqualTo(invalid);
            await Assert.That(await second.Completion is InvalidOperationException).IsEqualTo(invalid);
            if (invalid)
            {
                return;
            }

            await Assert.That(first.Items.Single()).IsSameReferenceAs(buffer);
            await Assert.That(second.Items.Single()).IsSameReferenceAs(buffer);
        });
}
