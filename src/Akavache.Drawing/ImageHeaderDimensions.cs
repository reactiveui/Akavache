// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Drawing;
#else
namespace Akavache.Drawing;
#endif

/// <summary>Reads image header dimensions and enforces bitmap allocation limits.</summary>
internal static class ImageHeaderDimensions
{
    /// <summary>Gets the BMP file signature.</summary>
    internal static ReadOnlySpan<byte> BmpMagicBytes => "BM"u8;

    /// <summary>Gets the GIF87a file signature.</summary>
    internal static ReadOnlySpan<byte> Gif87aMagicBytes => "GIF87a"u8;

    /// <summary>Gets the GIF89a file signature.</summary>
    internal static ReadOnlySpan<byte> Gif89aMagicBytes => "GIF89a"u8;

    /// <summary>Gets the JPEG file signature.</summary>
    internal static ReadOnlySpan<byte> JpegMagicBytes => [0xFF, 0xD8, 0xFF];

    /// <summary>Gets the PNG IHDR chunk marker.</summary>
    internal static ReadOnlySpan<byte> PngHeaderChunk => "IHDR"u8;

    /// <summary>Gets the PNG file signature.</summary>
    internal static ReadOnlySpan<byte> PngMagicBytes => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Gets the RIFF container signature.</summary>
    internal static ReadOnlySpan<byte> RiffMagicBytes => "RIFF"u8;

    /// <summary>Gets the WebP container signature.</summary>
    internal static ReadOnlySpan<byte> WebPMagicBytes => "WEBP"u8;

    /// <summary>Gets the VP8 extended chunk marker.</summary>
    internal static ReadOnlySpan<byte> Vp8ExtendedChunk => "VP8X"u8;

    /// <summary>Gets the VP8 key-frame signature.</summary>
    internal static ReadOnlySpan<byte> Vp8FrameMagicBytes => [0x9D, 0x01, 0x2A];

    /// <summary>Gets the VP8 lossless chunk marker.</summary>
    internal static ReadOnlySpan<byte> Vp8LosslessChunk => "VP8L"u8;

    /// <summary>Gets the VP8 lossy chunk marker.</summary>
    internal static ReadOnlySpan<byte> Vp8LossyChunk => "VP8 "u8;

    /// <summary>Checks encoded length and format dimensions before a bitmap decoder can allocate.</summary>
    /// <param name="buffer">The encoded image bytes.</param>
    /// <returns><see langword="true"/> when the image is supported and within allocation limits.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsWithinLimits(byte[]? buffer) => IsWithinLimits(buffer, ImageDecodeLimits.Default);

    /// <summary>Checks encoded length and format dimensions against the supplied decode limits.</summary>
    /// <param name="buffer">The encoded image bytes.</param>
    /// <param name="limits">The decode limits, or <see langword="null"/> to allow the bitmap loader to handle the image.</param>
    /// <returns>Whether the image can be passed to the loader.</returns>
    internal static bool IsWithinLimits(byte[]? buffer, ImageDecodeLimits? limits)
    {
        if (limits is null)
        {
            return buffer is not null;
        }

        if (buffer is null || buffer.Length < BitmapBufferExtensions.MinimumImageBytes || buffer.Length > limits.MaximumEncodedBytes)
        {
            return false;
        }

        return TryReadImageDimensions(buffer, out var width, out var height)
               && width != 0 && width <= limits.MaximumDimension
               && height != 0 && height <= limits.MaximumDimension
               && (ulong)width * height <= limits.MaximumPixels;
    }

    /// <summary>Reads dimensions from image formats supported by Akavache's image helpers.</summary>
    /// <param name="buffer">The encoded image bytes.</param>
    /// <param name="width">The declared image width.</param>
    /// <param name="height">The declared image height.</param>
    /// <returns><see langword="true"/> when a complete supported header supplied dimensions.</returns>
    internal static bool TryReadImageDimensions(byte[] buffer, out uint width, out uint height)
    {
        var image = buffer.AsSpan();
        if (image.StartsWith(PngMagicBytes))
        {
            return TryReadPngDimensions(image, out width, out height);
        }

        if (image.StartsWith(JpegMagicBytes))
        {
            return TryReadJpegDimensions(image, out width, out height);
        }

        if (image.StartsWith(Gif87aMagicBytes) || image.StartsWith(Gif89aMagicBytes))
        {
            return TryReadGifDimensions(image, out width, out height);
        }

        if (image.StartsWith(BmpMagicBytes))
        {
            return TryReadBmpDimensions(image, out width, out height);
        }

        if (image.StartsWith(RiffMagicBytes))
        {
            return TryReadWebPDimensions(image, out width, out height);
        }

        width = 0;
        height = 0;
        return false;
    }

    /// <summary>Reads dimensions from a PNG IHDR chunk.</summary>
    /// <param name="image">The encoded image bytes.</param>
    /// <param name="width">The declared image width.</param>
    /// <param name="height">The declared image height.</param>
    /// <returns>Whether the header contained dimensions.</returns>
    internal static bool TryReadPngDimensions(ReadOnlySpan<byte> image, out uint width, out uint height)
    {
        const int HeaderLengthOffset = 8;
        const uint RequiredHeaderLength = 13;
        const int ChunkTypeOffset = HeaderLengthOffset + sizeof(uint);
        const int WidthOffset = ChunkTypeOffset + sizeof(uint);
        const int HeightOffset = WidthOffset + sizeof(uint);

        if (image.Length >= HeightOffset + sizeof(uint)
            && BinaryPrimitives.ReadUInt32BigEndian(image.Slice(HeaderLengthOffset)) == RequiredHeaderLength
            && image.Slice(ChunkTypeOffset, PngHeaderChunk.Length).SequenceEqual(PngHeaderChunk))
        {
            width = BinaryPrimitives.ReadUInt32BigEndian(image.Slice(WidthOffset));
            height = BinaryPrimitives.ReadUInt32BigEndian(image.Slice(HeightOffset));
            return width != 0 && height != 0;
        }

        width = 0;
        height = 0;
        return false;
    }

    /// <summary>Reads dimensions from a JPEG start-of-frame segment.</summary>
    /// <param name="image">The encoded image bytes.</param>
    /// <param name="width">The declared image width.</param>
    /// <param name="height">The declared image height.</param>
    /// <returns>Whether the header contained dimensions.</returns>
    internal static bool TryReadJpegDimensions(ReadOnlySpan<byte> image, out uint width, out uint height)
    {
        const int FrameHeightOffset = 3;
        const int FrameWidthOffset = 5;
        const int MinimumFrameSegmentLength = FrameWidthOffset + sizeof(ushort);

        var offset = JpegMagicBytes.Length;
        while (TryReadJpegMarker(image, ref offset, out var marker))
        {
            if (IsStandaloneJpegMarker(marker))
            {
                continue;
            }

            if (marker == 0xDA || !TryReadJpegSegmentLength(image.Slice(offset), out var segmentLength))
            {
                break;
            }

            if (IsJpegStartOfFrame(marker) && segmentLength >= MinimumFrameSegmentLength)
            {
                height = BinaryPrimitives.ReadUInt16BigEndian(image.Slice((offset + FrameHeightOffset)));
                width = BinaryPrimitives.ReadUInt16BigEndian(image.Slice((offset + FrameWidthOffset)));
                return width != 0 && height != 0;
            }

            offset += segmentLength;
        }

        width = 0;
        height = 0;
        return false;
    }

    /// <summary>Skips marker fill bytes and reads the next JPEG marker code.</summary>
    /// <param name="image">The encoded image bytes.</param>
    /// <param name="offset">The offset to advance past the marker.</param>
    /// <param name="marker">The marker code.</param>
    /// <returns>Whether a marker code was available.</returns>
    internal static bool TryReadJpegMarker(ReadOnlySpan<byte> image, ref int offset, out byte marker)
    {
        while (offset < image.Length && image[offset] == 0xFF)
        {
            offset++;
        }

        if (offset >= image.Length)
        {
            marker = 0;
            return false;
        }

        marker = image[offset];
        offset++;
        return true;
    }

    /// <summary>Reads the JPEG segment length and checks that it fits in the remaining bytes.</summary>
    /// <param name="segment">The remaining image bytes starting at the length field.</param>
    /// <param name="length">The total segment length including the length field.</param>
    /// <returns>Whether the segment length is valid.</returns>
    internal static bool TryReadJpegSegmentLength(ReadOnlySpan<byte> segment, out ushort length)
    {
        length = segment.Length >= sizeof(ushort) ? BinaryPrimitives.ReadUInt16BigEndian(segment) : (ushort)0;
        return length >= sizeof(ushort) && length <= segment.Length;
    }

    /// <summary>Identifies JPEG markers without a segment length.</summary>
    /// <param name="marker">The marker code.</param>
    /// <returns>Whether the marker stands alone.</returns>
    internal static bool IsStandaloneJpegMarker(byte marker) =>
        marker is 0x01 or 0xD8 or 0xD9 or (>= 0xD0 and <= 0xD7);

    /// <summary>Identifies JPEG markers that carry frame dimensions.</summary>
    /// <param name="marker">The marker code.</param>
    /// <returns>Whether the marker starts a frame.</returns>
    internal static bool IsJpegStartOfFrame(byte marker) =>
        marker is >= 0xC0 and <= 0xCF && marker is not 0xC4 and not 0xC8 and not 0xCC;

    /// <summary>Reads dimensions from a GIF logical screen descriptor.</summary>
    /// <param name="image">The encoded image bytes.</param>
    /// <param name="width">The declared image width.</param>
    /// <param name="height">The declared image height.</param>
    /// <returns>Whether the header contained dimensions.</returns>
    internal static bool TryReadGifDimensions(ReadOnlySpan<byte> image, out uint width, out uint height)
    {
        const int WidthOffset = 6;
        const int HeightOffset = WidthOffset + sizeof(ushort);

        if (image.Length >= HeightOffset + sizeof(ushort))
        {
            width = BinaryPrimitives.ReadUInt16LittleEndian(image.Slice(WidthOffset));
            height = BinaryPrimitives.ReadUInt16LittleEndian(image.Slice(HeightOffset));
            return width != 0 && height != 0;
        }

        width = 0;
        height = 0;
        return false;
    }

    /// <summary>Reads dimensions from a supported BMP DIB header.</summary>
    /// <param name="image">The encoded image bytes.</param>
    /// <param name="width">The declared image width.</param>
    /// <param name="height">The declared image height.</param>
    /// <returns>Whether the header contained dimensions.</returns>
    internal static bool TryReadBmpDimensions(ReadOnlySpan<byte> image, out uint width, out uint height)
    {
        const int DibHeaderSizeOffset = 14;
        const uint CoreHeaderSize = 12;
        const uint InfoHeaderSize = 40;
        const int WidthOffset = DibHeaderSizeOffset + sizeof(uint);
        const int CoreHeightOffset = WidthOffset + sizeof(ushort);
        const int InfoHeightOffset = WidthOffset + sizeof(int);

        if (image.Length < InfoHeightOffset + sizeof(int))
        {
            width = 0;
            height = 0;
            return false;
        }

        var dibHeaderSize = BinaryPrimitives.ReadUInt32LittleEndian(image.Slice(DibHeaderSizeOffset));
        if (dibHeaderSize == CoreHeaderSize)
        {
            width = BinaryPrimitives.ReadUInt16LittleEndian(image.Slice(WidthOffset));
            height = BinaryPrimitives.ReadUInt16LittleEndian(image.Slice(CoreHeightOffset));
            return width != 0 && height != 0;
        }

        if (dibHeaderSize >= InfoHeaderSize)
        {
            var signedWidth = BinaryPrimitives.ReadInt32LittleEndian(image.Slice(WidthOffset));
            var signedHeight = BinaryPrimitives.ReadInt32LittleEndian(image.Slice(InfoHeightOffset));
            if (signedWidth > 0 && signedHeight is not 0 and not int.MinValue)
            {
                width = (uint)signedWidth;
                height = (uint)Math.Abs(signedHeight);
                return true;
            }
        }

        width = 0;
        height = 0;
        return false;
    }

    /// <summary>Reads dimensions from VP8, VP8L, or VP8X chunks in a WebP container.</summary>
    /// <param name="image">The encoded image bytes.</param>
    /// <param name="width">The declared image width.</param>
    /// <param name="height">The declared image height.</param>
    /// <returns>Whether the header contained dimensions.</returns>
    internal static bool TryReadWebPDimensions(ReadOnlySpan<byte> image, out uint width, out uint height)
    {
        const int FourCcLength = sizeof(uint);
        const int FormTypeOffset = FourCcLength + sizeof(uint);
        const int FirstChunkOffset = FormTypeOffset + FourCcLength;
        const int ChunkHeaderLength = FourCcLength + sizeof(uint);

        if (image.Length >= FirstChunkOffset + ChunkHeaderLength && image.Slice(FormTypeOffset, FourCcLength).SequenceEqual(WebPMagicBytes))
        {
            var remaining = image.Slice(FirstChunkOffset);
            while (remaining.Length >= ChunkHeaderLength)
            {
                var chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(remaining.Slice(FourCcLength));
                var payload = remaining.Slice(ChunkHeaderLength);
                if (chunkSize > payload.Length)
                {
                    break;
                }

                if (TryReadWebPChunkDimensions(remaining.Slice(0, FourCcLength), payload.Slice(0, (int)chunkSize), out width, out height))
                {
                    return width != 0 && height != 0;
                }

                var paddedChunkSize = (long)chunkSize + (chunkSize & 1);
                if (paddedChunkSize > payload.Length)
                {
                    break;
                }

                remaining = payload.Slice((int)paddedChunkSize);
            }
        }

        width = 0;
        height = 0;
        return false;
    }

    /// <summary>Reads dimensions from a recognized WebP chunk header.</summary>
    /// <param name="chunk">The chunk FourCC.</param>
    /// <param name="payload">The bytes in the chunk.</param>
    /// <param name="width">The declared width.</param>
    /// <param name="height">The declared height.</param>
    /// <returns>Whether the chunk supplied dimensions.</returns>
    internal static bool TryReadWebPChunkDimensions(ReadOnlySpan<byte> chunk, ReadOnlySpan<byte> payload, out uint width, out uint height)
    {
        const int UInt24Size = 3;
        const int ExtendedWidthOffset = sizeof(uint);
        const int ExtendedHeightOffset = ExtendedWidthOffset + UInt24Size;
        const int LosslessDimensionBitCount = 14;
        const uint DimensionMask = 0x3FFF;
        const int LossyFrameCodeOffset = 3;
        const int LossyWidthOffset = 6;
        const int LossyHeightOffset = LossyWidthOffset + sizeof(ushort);

        if (chunk.SequenceEqual(Vp8ExtendedChunk) && payload.Length >= ExtendedHeightOffset + UInt24Size)
        {
            width = ReadUInt24LittleEndian(payload.Slice(ExtendedWidthOffset)) + 1;
            height = ReadUInt24LittleEndian(payload.Slice(ExtendedHeightOffset)) + 1;
            return true;
        }

        if (chunk.SequenceEqual(Vp8LosslessChunk) && payload.Length >= 1 + sizeof(uint) && payload[0] == 0x2F)
        {
            var dimensionBits = BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(1));
            width = (dimensionBits & DimensionMask) + 1;
            height = ((dimensionBits >> LosslessDimensionBitCount) & DimensionMask) + 1;
            return true;
        }

        if (chunk.SequenceEqual(Vp8LossyChunk)
            && payload.Length >= LossyHeightOffset + sizeof(ushort)
            && payload.Slice(LossyFrameCodeOffset, Vp8FrameMagicBytes.Length).SequenceEqual(Vp8FrameMagicBytes))
        {
            width = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(LossyWidthOffset)) & DimensionMask;
            height = BinaryPrimitives.ReadUInt16LittleEndian(payload.Slice(LossyHeightOffset)) & DimensionMask;
            return true;
        }

        width = 0;
        height = 0;
        return false;
    }

    /// <summary>Reads an unsigned little-endian 24-bit integer.</summary>
    /// <param name="value">The bytes starting at the encoded integer.</param>
    /// <returns>The decoded integer.</returns>
    internal static uint ReadUInt24LittleEndian(ReadOnlySpan<byte> value)
    {
        const int UpperByteOffset = 2;
        const int UpperByteShift = 16;
        return BinaryPrimitives.ReadUInt16LittleEndian(value) | ((uint)value[UpperByteOffset] << UpperByteShift);
    }
}
