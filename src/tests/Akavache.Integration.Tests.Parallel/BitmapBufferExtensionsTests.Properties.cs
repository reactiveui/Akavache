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
    /// <summary>Minimum accepted image buffer length.</summary>
    private const int MinimumBuffer = 64;

    /// <summary>Largest generated buffer.</summary>
    private const int MaximumBuffer = 128;

    /// <summary>Null or undersized data errors; accepted bytes pass through unchanged.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BitmapGuardsShouldMatchTheLengthLimit() =>
        Gen.Byte.Array[0, MaximumBuffer].Null().SampleAsync(async static buffer =>
        {
            var first = RecordingObserver<byte[]>.Attach(BitmapBufferExtensions.ThrowOnBadImageBuffer(buffer));
            var second = RecordingObserver<byte[]>.Attach(BitmapBufferExtensions.ThrowOnNullOrBadImageBuffer(buffer));
            var invalid = buffer is null || buffer.Length < MinimumBuffer;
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
