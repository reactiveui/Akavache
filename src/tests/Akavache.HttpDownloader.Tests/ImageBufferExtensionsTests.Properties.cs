// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for the minimum image buffer size.</summary>
public class ImageBufferExtensionsTests
{
    /// <summary>Smallest accepted image buffer.</summary>
    private const int MinimumBuffer = 64;

    /// <summary>Largest generated buffer.</summary>
    private const int MaximumBuffer = 128;

    /// <summary>Both guards reject short data and return the same buffer when it is large enough.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BufferGuardsShouldMatchTheSizeBoundary() =>
        Gen.Byte.Array[0, MaximumBuffer].Null().SampleAsync(async static buffer =>
        {
            var result = RecordingObserver<byte[]>.Attach(buffer.ThrowOnBadImageBuffer());
            var detailed = RecordingObserver<byte[]>.Attach(buffer.ThrowOnNullOrBadImageBuffer());
            var error = await result.Completion;
            var detailedError = await detailed.Completion;
            if (buffer is null || buffer.Length < MinimumBuffer)
            {
                await Assert.That(error).IsTypeOf<InvalidOperationException>();
                await Assert.That(detailedError?.Message).IsEqualTo(buffer is null ? "Image data is null" : error!.Message);
            }
            else
            {
                await Assert.That(error).IsNull();
                await Assert.That(detailedError).IsNull();
                await Assert.That(result.Items.Single()).IsSameReferenceAs(buffer);
                await Assert.That(detailed.Items.Single()).IsSameReferenceAs(buffer);
            }
        });
}
