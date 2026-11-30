// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Helpers;
#else
namespace Akavache.Helpers;
#endif

/// <summary>Keeps BSON element allocations within the bytes available in the input stream.</summary>
/// <param name="stream">The seekable stream over the BSON payload.</param>
internal sealed class BoundedBsonBinaryReader(Stream stream) : BinaryReader(stream)
{
    /// <summary>The stream position immediately after the last four-byte value.</summary>
    private long _lengthPrefixEnd = -1;

    /// <summary>The last four-byte value read from the stream.</summary>
    private int _lengthPrefix;

    /// <inheritdoc/>
    public override int ReadInt32()
    {
        _lengthPrefix = base.ReadInt32();
        _lengthPrefixEnd = BaseStream.Position;
        return _lengthPrefix;
    }

    /// <inheritdoc/>
    public override int Read(byte[] buffer, int index, int count)
    {
        // Newtonsoft.Json.Bson uses this overload to read a string body immediately
        // after its length, which it can then use to size a StringBuilder.
        var position = BaseStream.Position;
        if (position == _lengthPrefixEnd && (_lengthPrefix <= 0 || _lengthPrefix > BaseStream.Length - position))
        {
            throw new EndOfStreamException();
        }

        return base.Read(buffer, index, count);
    }

    /// <inheritdoc/>
    public override byte[] ReadBytes(int count)
    {
        // BinaryReader allocates for the requested count before reading the stream.
        if (count > BaseStream.Length - BaseStream.Position)
        {
            throw new EndOfStreamException();
        }

        return base.ReadBytes(count);
    }
}
