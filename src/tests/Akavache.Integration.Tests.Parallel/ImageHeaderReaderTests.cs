// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Exercises the individual encoded image header readers.</summary>
public class ImageHeaderReaderTests
{
    /// <summary>Length of the padded BMP fixture.</summary>
    private const int BufferLength = 64;

    /// <summary>Offset of the BMP DIB header size.</summary>
    private const int DibOffset = 14;

    /// <summary>Size of a BMP core DIB header.</summary>
    private const int CoreHeaderLength = 12;

    /// <summary>Offset of the BMP width.</summary>
    private const int BmpWidthOffset = 18;

    /// <summary>Width encoded in supported image fixtures.</summary>
    private const int ExpectedWidth = 23;

    /// <summary>Offset of the BMP core header height.</summary>
    private const int BmpCoreHeightOffset = 20;

    /// <summary>Height encoded in supported image fixtures.</summary>
    private const int ExpectedHeight = 17;

    /// <summary>JPEG sample precision in bits.</summary>
    private const int JpegSamplePrecision = 8;

    /// <summary>Length of the WebP fixture with a padded metadata chunk.</summary>
    private const int WebPBufferLength = 48;

    /// <summary>Offset of the RIFF form type.</summary>
    private const int FormOffset = 8;

    /// <summary>Offset of the first RIFF chunk.</summary>
    private const int FirstChunkOffset = 12;

    /// <summary>Offset of the VP8X chunk after the padded metadata.</summary>
    private const int ExtendedChunkOffset = 22;

    /// <summary>Offset of the VP8X chunk length.</summary>
    private const int ExtendedChunkLengthOffset = 26;

    /// <summary>Size of the VP8X payload.</summary>
    private const int ExtendedPayloadLength = 10;

    /// <summary>Offset of the VP8X canvas width.</summary>
    private const int ExtendedWidthOffset = 34;

    /// <summary>Offset of the VP8X canvas height.</summary>
    private const int ExtendedHeightOffset = 37;

    /// <summary>Offset of the first RIFF chunk length.</summary>
    private const int ChunkLengthOffset = 16;

    /// <summary>Length of a RIFF header and one-byte chunk without padding.</summary>
    private const int TruncatedLength = 21;

    /// <summary>Core BMP headers use unsigned sixteen bit dimensions.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsCoreBmpDimensions()
    {
        var image = new byte[BufferLength];
        "BM"u8.CopyTo(image);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(DibOffset), CoreHeaderLength);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(BmpWidthOffset), ExpectedWidth);
        BinaryPrimitives.WriteUInt16LittleEndian(image.AsSpan(BmpCoreHeightOffset), ExpectedHeight);
        await Assert.That(ImageHeaderDimensions.TryReadImageDimensions(image, out var width, out var height)).IsTrue();
        await Assert.That(width).IsEqualTo((uint)ExpectedWidth);
        await Assert.That(height).IsEqualTo((uint)ExpectedHeight);
    }

    /// <summary>JPEG permits standalone markers and metadata before the frame.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsJpegAfterStandaloneAndMetadataMarkers()
    {
        byte[] image = [255, 216, 255, 255, 1, 255, 208, 255, 224, 0, 2, 255, 192, 0, 7, JpegSamplePrecision, 0, ExpectedHeight, 0, ExpectedWidth];
        await Assert.That(ImageHeaderDimensions.TryReadImageDimensions(image, out var width, out var height)).IsTrue();
        await Assert.That(width).IsEqualTo((uint)ExpectedWidth);
        await Assert.That(height).IsEqualTo((uint)ExpectedHeight);
    }

    /// <summary>JPEG scan data and truncated markers cannot provide frame dimensions.</summary>
    /// <param name="image">The truncated JPEG header.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(new byte[] { 255, 216, 255, 218 })]
    [Arguments(new byte[] { 255, 216, 255, 255 })]
    [Arguments(new byte[] { 255, 216, 255, 224, 0 })]
    public async Task RejectsJpegWithoutFrame(byte[] image)
    {
        await Assert.That(ImageHeaderDimensions.TryReadJpegDimensions(image, out var width, out var height)).IsFalse();
        await Assert.That(width).IsEqualTo(0U);
        await Assert.That(height).IsEqualTo(0U);
    }

    /// <summary>Short format headers fail without reporting dimensions.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task RejectsShortHeaders()
    {
        await Assert.That(ImageHeaderDimensions.TryReadBmpDimensions([], out _, out _)).IsFalse();
        await Assert.That(ImageHeaderDimensions.TryReadGifDimensions([], out _, out _)).IsFalse();
        await Assert.That(ImageHeaderDimensions.TryReadPngDimensions([], out _, out _)).IsFalse();
        await Assert.That(ImageHeaderDimensions.TryReadWebPDimensions([], out _, out _)).IsFalse();
    }

    /// <summary>RIFF padding and unrelated chunks are skipped before VP8X dimensions.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsWebPAfterPaddedMetadata()
    {
        var image = new byte[WebPBufferLength];
        "RIFF"u8.CopyTo(image);
        "WEBP"u8.CopyTo(image.AsSpan(FormOffset));
        "JUNK"u8.CopyTo(image.AsSpan(FirstChunkOffset));
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(ChunkLengthOffset), 1);
        "VP8X"u8.CopyTo(image.AsSpan(ExtendedChunkOffset));
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(ExtendedChunkLengthOffset), ExtendedPayloadLength);
        image[ExtendedWidthOffset] = ExpectedWidth - 1;
        image[ExtendedHeightOffset] = ExpectedHeight - 1;
        await Assert.That(ImageHeaderDimensions.TryReadImageDimensions(image, out var width, out var height)).IsTrue();
        await Assert.That(width).IsEqualTo((uint)ExpectedWidth);
        await Assert.That(height).IsEqualTo((uint)ExpectedHeight);
    }

    /// <summary>Lossless WebP packs each dimension into fourteen bits.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsLosslessWebPDimensions()
    {
        byte[] payload = [0x2F, ExpectedWidth - 1, 0, 4, 0];
        await Assert.That(ImageHeaderDimensions.TryReadWebPChunkDimensions("VP8L"u8, payload, out var width, out var height)).IsTrue();
        await Assert.That(width).IsEqualTo((uint)ExpectedWidth);
        await Assert.That(height).IsEqualTo((uint)ExpectedHeight);
    }

    /// <summary>Lossy WebP masks scaling bits in the frame dimensions.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsLossyWebPDimensions()
    {
        byte[] payload = [0, 0, 0, 157, 1, 42, ExpectedWidth, 192, ExpectedHeight, 128];
        await Assert.That(ImageHeaderDimensions.TryReadWebPChunkDimensions("VP8 "u8, payload, out var width, out var height)).IsTrue();
        await Assert.That(width).IsEqualTo((uint)ExpectedWidth);
        await Assert.That(height).IsEqualTo((uint)ExpectedHeight);
    }

    /// <summary>Unsupported DIB headers cannot supply dimensions.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task RejectsUnsupportedBmpHeader()
    {
        await Assert.That(ImageHeaderDimensions.TryReadBmpDimensions(new byte[BufferLength], out var width, out var height)).IsFalse();
        await Assert.That(width).IsEqualTo(0U);
        await Assert.That(height).IsEqualTo(0U);
    }

    /// <summary>Truncated RIFF chunks and missing padding are rejected.</summary>
    /// <param name="declaredSize">The declared chunk payload length.</param>
    /// <returns>A task.</returns>
    [Test]
    [Arguments(2U)]
    [Arguments(1U)]
    public async Task RejectsTruncatedWebPChunks(uint declaredSize)
    {
        var image = new byte[TruncatedLength];
        "RIFF"u8.CopyTo(image);
        "WEBP"u8.CopyTo(image.AsSpan(FormOffset));
        "JUNK"u8.CopyTo(image.AsSpan(FirstChunkOffset));
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(ChunkLengthOffset), declaredSize);
        await Assert.That(ImageHeaderDimensions.TryReadWebPDimensions(image, out var width, out var height)).IsFalse();
        await Assert.That(width).IsEqualTo(0U);
        await Assert.That(height).IsEqualTo(0U);
    }
}
