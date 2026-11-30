// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Newtonsoft.Json;
using Newtonsoft.Json.Bson;

// Both serializers ship a JsonException, and both namespaces are imported here, so the bare
// name binds to neither. Aliasing keeps each catch clause short and says which stack threw.
using NewtonsoftJsonException = Newtonsoft.Json.JsonException;
using SystemTextJsonException = System.Text.Json.JsonException;

#if REACTIVE_SHIM
namespace Akavache.Reactive.SystemTextJson;
#else
namespace Akavache.SystemTextJson;
#endif

/// <summary>
/// A BSON serializer that uses Newtonsoft.Json.Bson for BSON encoding/decoding
/// and System.Text.Json for object serialization.
/// </summary>
[System.Diagnostics.DebuggerDisplay("SystemJsonBsonSerializer: {Options}")]
public partial class SystemJsonBsonSerializer : ISerializer
{
    /// <summary>Byte width of the length field every BSON document opens with.</summary>
    private const int BsonLengthPrefixSize = 4;

    /// <summary>
    /// Slack allowed between the length a BSON document declares and the buffer actually handed
    /// over, so a payload carrying a trailing framing byte or two still reads as plausible.
    /// </summary>
    private const int BsonLengthTolerance = 100;

    /// <summary>The inner JSON serializer used for the JSON fallback path.</summary>
    private readonly SystemJsonSerializer _jsonSerializer = new();

    /// <summary>Gets or sets the JSON serializer options for customizing serialization behavior.</summary>
    public JsonSerializerOptions? Options
    {
        get => _jsonSerializer.Options;
        set => _jsonSerializer.Options = value;
    }

    /// <inheritdoc/>
    public DateTimeKind? ForcedDateTimeKind { get; set; } = DateTimeKind.Utc;

    /// <summary>Checks if data might be BSON format.</summary>
    /// <param name="data">The data to check.</param>
    /// <returns>True if data might be BSON.</returns>
    public static bool IsPotentialBsonData(byte[] data)
    {
        if (data is null || data.Length <= BsonLengthPrefixSize)
        {
            return false;
        }

        var documentLength = BitConverter.ToInt32(data, 0);

        if (documentLength <= BsonLengthPrefixSize || documentLength > data.Length + BsonLengthTolerance)
        {
            return false;
        }

        var firstChar = data[BsonLengthPrefixSize];

        // A complete BSON frame can start with the same byte as a JSON opener.
        return firstChar is not ((byte)'{' or (byte)'[' or (byte)'"')
            && ((documentLength == data.Length && data[^1] == 0) || !BinaryHelpers.StartsWithJsonOpener(data));
    }

    /// <summary>
    /// Deserializes from bytes using the provided <see cref="JsonTypeInfo{T}"/> for
    /// AOT-safe deserialization. BSON decoding is not AOT-friendly, so this overload
    /// routes through the sibling <see cref="SystemJsonSerializer.DeserializeAot{T}"/>
    /// method and returns a plain JSON result.
    /// </summary>
    /// <typeparam name="T">The type to deserialize to.</typeparam>
    /// <param name="bytes">The bytes.</param>
    /// <param name="jsonTypeInfo">The JSON type information for AOT-safe deserialization.</param>
    /// <returns>The deserialized instance.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T? DeserializeAot<T>(byte[] bytes, JsonTypeInfo<T> jsonTypeInfo) =>
        SystemJsonSerializer.DeserializeAot(bytes, jsonTypeInfo);

    /// <summary>
    /// Serializes to bytes using the provided <see cref="JsonTypeInfo{T}"/> for
    /// AOT-safe serialization. BSON encoding is not AOT-friendly, so this overload
    /// routes through <see cref="SystemJsonSerializer.SerializeAot{T}"/> and emits
    /// plain JSON bytes.
    /// </summary>
    /// <typeparam name="T">The type to serialize.</typeparam>
    /// <param name="item">The item to serialize.</param>
    /// <param name="jsonTypeInfo">The JSON type information for AOT-safe serialization.</param>
    /// <returns>The serialized bytes.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte[] SerializeAot<T>(T item, JsonTypeInfo<T> jsonTypeInfo) =>
        SystemJsonSerializer.SerializeAot(item, jsonTypeInfo);

    /// <inheritdoc/>
    [RequiresUnreferencedCode("Reflection-based BSON deserialization. For AOT-safe paths use the JsonTypeInfo overload (JSON only).")]
    [RequiresDynamicCode("Reflection-based BSON deserialization. For AOT-safe paths use the JsonTypeInfo overload (JSON only).")]
    public T? Deserialize<T>(byte[] bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return default;
        }

        // Try BSON first
        // DeserializeBsonFormat is exception-safe and returns default on failure, so no
        // wrapping try/catch is needed here.
        if (IsPotentialBsonData(bytes))
        {
            var bsonResult = DeserializeBsonFormat<T>(bytes);
            if (bsonResult is not null || typeof(T).IsValueType)
            {
                return bsonResult;
            }
        }

        // Fall back to JSON deserialization
        try
        {
            return _jsonSerializer.Deserialize<T>(bytes);
        }
        catch
        {
            return default;
        }
    }

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [RequiresUnreferencedCode("Reflection-based BSON serialization. For AOT-safe paths use the JsonTypeInfo overload (JSON only).")]
    [RequiresDynamicCode("Reflection-based BSON serialization. For AOT-safe paths use the JsonTypeInfo overload (JSON only).")]
    public byte[] Serialize<T>(T item) => SerializeToBson(item);

    /// <summary>Normalizes DateTime formats from Newtonsoft.Json to System.Text.Json compatible format.</summary>
    /// <param name="jsonString">The JSON string to normalize.</param>
    /// <returns>Normalized JSON string.</returns>
    internal static string NormalizeDateTimeFormats(string jsonString)
    {
        var dateTimeTickPattern = GetDateRegex();

        return dateTimeTickPattern.Replace(jsonString, static match =>
        {
            if (!long.TryParse(match.Groups[1].Value, out var ticks))
            {
                return match.Value;
            }

            try
            {
                DateTime dateTime = new(ticks, DateTimeKind.Utc);
                var isoString = dateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
                return $"\"Date\":\"{isoString}\"";
            }
            catch
            {
                return match.Value;
            }
        });
    }

    /// <summary>Attempts to decode <paramref name="jsonString"/> as an <see cref="ObjectWrapper{T}"/>, preferring System.Text.Json and falling back to Newtonsoft.Json.</summary>
    /// <typeparam name="T">The wrapped value type.</typeparam>
    /// <param name="jsonString">The JSON string to decode.</param>
    /// <param name="options">The System.Text.Json options to use.</param>
    /// <param name="value">When this method returns <see langword="true"/>, contains the unwrapped value; otherwise <c>default</c>.</param>
    /// <returns><see langword="true"/> if either serializer produced a non-null wrapper.</returns>
    [RequiresUnreferencedCode("Reflection-based BSON deserialization.")]
    [RequiresDynamicCode("Reflection-based BSON deserialization.")]
    internal static bool TryUnwrapObjectWrapper<T>(string jsonString, JsonSerializerOptions options, out T? value)
    {
        try
        {
            var normalizedJson = NormalizeDateTimeFormats(jsonString);
            var stjWrapper = System.Text.Json.JsonSerializer.Deserialize<ObjectWrapper<T>>(normalizedJson, options);
            if (stjWrapper is not null)
            {
                value = stjWrapper.Value;
                return true;
            }
        }
        catch (SystemTextJsonException)
        {
            // Not a System.Text.Json-shaped wrapper. Fall through to Newtonsoft.
        }

        try
        {
            var newtonsoftWrapper = JsonConvert.DeserializeObject<ObjectWrapper<T>>(jsonString);
            if (newtonsoftWrapper is not null)
            {
                value = newtonsoftWrapper.Value;
                return true;
            }
        }
        catch (NewtonsoftJsonException)
        {
            // Not a Newtonsoft-shaped wrapper either. The caller falls through to direct
            // deserialization.
        }

        value = default;
        return false;
    }

    /// <summary>Serializes <paramref name="item"/> to BSON bytes, falling back to plain JSON on failure.</summary>
    /// <typeparam name="T">The type to serialize.</typeparam>
    /// <param name="item">The item to serialize.</param>
    /// <returns>The serialized BSON (or JSON fallback) bytes.</returns>
    [RequiresUnreferencedCode("Reflection-based BSON serialization.")]
    [RequiresDynamicCode("Reflection-based BSON serialization.")]
    internal byte[] SerializeToBson<T>(T item)
    {
        try
        {
            ObjectWrapper<T> wrapper = new(item);
            var options = _jsonSerializer.GetEffectiveOptions();
            var jsonString = System.Text.Json.JsonSerializer.Serialize(wrapper, options);
            var token = Newtonsoft.Json.Linq.JToken.Parse(jsonString);

            using MemoryStream ms = new(capacity: 256);
            using BsonDataWriter writer = new(ms);
            token.WriteTo(writer);
            return ms.ToArray();
        }
        catch
        {
            // Fall back to JSON
            return _jsonSerializer.Serialize(item);
        }
    }

    /// <summary>
    /// Attempts to decode <paramref name="bytes"/> as BSON, unwrapping any
    /// <see cref="ObjectWrapper{T}"/> payload and falling back to direct
    /// JSON/Newtonsoft deserialization on failure.
    /// </summary>
    /// <typeparam name="T">The type to deserialize to.</typeparam>
    /// <param name="bytes">The BSON bytes to decode.</param>
    /// <returns>The deserialized value, or <c>default</c> if all paths fail.</returns>
    [RequiresUnreferencedCode("Reflection-based BSON deserialization.")]
    [RequiresDynamicCode("Reflection-based BSON deserialization.")]
    internal T? DeserializeBsonFormat<T>(byte[] bytes)
    {
        try
        {
            using var binaryReader = new BoundedBsonBinaryReader(ReadOnlyMemoryStreamCompat.OpenRead(bytes));
            using BsonDataReader reader = new(binaryReader) { CloseInput = false };

            if (ForcedDateTimeKind.HasValue)
            {
                reader.DateTimeKindHandling = ForcedDateTimeKind.Value;
            }

            var token = Newtonsoft.Json.Linq.JToken.ReadFrom(reader);
            var jsonString = token.ToString(Formatting.None);

            if (jsonString.Contains("\"Value\":")
                && TryUnwrapObjectWrapper<T>(jsonString, _jsonSerializer.GetEffectiveOptions(), out var wrappedValue))
            {
                return wrappedValue;
            }

            try
            {
                var normalizedJson = NormalizeDateTimeFormats(jsonString);
                var directOptions = _jsonSerializer.GetEffectiveOptions();
                return System.Text.Json.JsonSerializer.Deserialize<T>(normalizedJson, directOptions);
            }
            catch (SystemTextJsonException)
            {
                // System.Text.Json cannot read this shape; try Newtonsoft as a last resort.
            }
            catch (NotSupportedException)
            {
                // The target type has no System.Text.Json converter; Newtonsoft may still cope.
            }

            try
            {
                return JsonConvert.DeserializeObject<T>(jsonString);
            }
            catch (NewtonsoftJsonException)
            {
                // Neither serializer can read the payload; the caller gets the default value.
            }
        }
        catch (NewtonsoftJsonException)
        {
            // The buffer is not readable as BSON at all. A malformed or truncated document
            // arrives here too: the reader wraps the underlying end-of-stream as a read error
            // rather than letting it escape, and the stream is memory over the caller's array.
        }
        catch (ArgumentException)
        {
            // The BSON reader also uses argument errors for invalid element types and values.
        }

        return default;
    }

    /// <summary>Wraps a value so that primitive and root-level types can be encoded as a BSON document (BSON requires an object root).</summary>
    /// <typeparam name="T">The wrapped value type.</typeparam>
    internal class ObjectWrapper<T>
    {
        /// <summary>Initializes a new instance of the <see cref="ObjectWrapper{T}"/> class.</summary>
        public ObjectWrapper()
        {
        }

        /// <summary>Initializes a new instance of the <see cref="ObjectWrapper{T}"/> class with the supplied value.</summary>
        /// <param name="value">The value to wrap.</param>
        public ObjectWrapper(T? value) => Value = value;

        /// <summary>Gets or sets the wrapped value.</summary>
        /// <remarks>
        /// Must stay public. System.Text.Json ignores a non-public property without reporting
        /// anything, so narrowing this to match the wrapper's own accessibility makes every
        /// wrapped payload round-trip as an empty object instead of failing loudly.
        /// </remarks>
        public T? Value { get; set; }
    }
}
