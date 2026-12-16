// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

#if REACTIVE_SHIM
namespace Akavache.Reactive.SystemTextJson;
#else
namespace Akavache.SystemTextJson;
#endif

/// <summary>A serializer using System.Text.Json for JSON serialization.</summary>
[System.Diagnostics.DebuggerDisplay("SystemJsonSerializer: {Options}")]
public class SystemJsonSerializer : ISerializer
{
    /// <summary>
    /// Baseline options used when the caller has supplied none. Shared rather than rebuilt per
    /// call because it is only ever read from — every caller receives a copy.
    /// </summary>
    private static readonly JsonSerializerOptions SerializerDefaults = new();

    /// <summary>Gets or sets the JSON serializer options for customizing serialization behavior.</summary>
    public JsonSerializerOptions? Options { get; set; }

    /// <inheritdoc/>
    public DateTimeKind? ForcedDateTimeKind { get; set; }

    /// <summary>Gets the generated metadata used when this serializer is configured with a JSON context.</summary>
    internal JsonSerializerContext? Context { get; init; }

    /// <summary>
    /// Deserializes from bytes using the provided <see cref="JsonTypeInfo{T}"/> for
    /// AOT-safe deserialization. Static because the <see cref="JsonTypeInfo{T}"/>
    /// already encodes every option the serializer would otherwise read from
    /// <see cref="Options"/>; the dispatch extension method in
    /// <c>Akavache.SystemTextJson.Bson</c> calls into this directly.
    /// </summary>
    /// <typeparam name="T">The type to deserialize to.</typeparam>
    /// <param name="bytes">The bytes.</param>
    /// <param name="jsonTypeInfo">The JSON type information for AOT-safe deserialization.</param>
    /// <returns>The deserialized instance, or <c>default</c> when <paramref name="bytes"/> is null or empty.</returns>
    public static T? DeserializeAot<T>(byte[] bytes, JsonTypeInfo<T> jsonTypeInfo) => bytes is null || bytes.Length == 0
        ? default
        : JsonSerializer.Deserialize(bytes, jsonTypeInfo);

    /// <summary>Serializes to bytes using the provided <see cref="JsonTypeInfo{T}"/> for AOT-safe serialization. Static for the same reason as <see cref="DeserializeAot{T}"/>.</summary>
    /// <typeparam name="T">The type to serialize.</typeparam>
    /// <param name="item">The item to serialize.</param>
    /// <param name="jsonTypeInfo">The JSON type information for AOT-safe serialization.</param>
    /// <returns>The serialized bytes.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static byte[] SerializeAot<T>(T item, JsonTypeInfo<T> jsonTypeInfo) =>
        JsonSerializer.SerializeToUtf8Bytes(item, jsonTypeInfo);

    /// <inheritdoc/>
    [RequiresUnreferencedCode("Reflection-based JSON deserialization. For AOT, use the JsonTypeInfo overload.")]
    [RequiresDynamicCode("Reflection-based JSON deserialization. For AOT, use the JsonTypeInfo overload.")]
    public T? Deserialize<T>(byte[] bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return default;
        }

        return Context is { } context
            ? DeserializeAot(bytes, GetTypeInfo<T>(context))
            : JsonSerializer.Deserialize<T>(bytes, GetEffectiveOptions());
    }

    /// <inheritdoc/>
    [RequiresUnreferencedCode("Reflection-based JSON serialization. For AOT, use the JsonTypeInfo overload.")]
    [RequiresDynamicCode("Reflection-based JSON serialization. For AOT, use the JsonTypeInfo overload.")]
    public byte[] Serialize<T>(T item) =>
        Context is { } context
            ? SerializeAot(item, GetTypeInfo<T>(context))
            : JsonSerializer.SerializeToUtf8Bytes(item, GetEffectiveOptions());

    /// <summary>Gets the effective JsonSerializerOptions for this serializer.</summary>
    /// <returns>The configured JsonSerializerOptions.</returns>
    [SuppressMessage("Design", "CA1024:Use properties where appropriate", Justification = "This is deliberately a method to allow for customization and extension.")]
    public JsonSerializerOptions GetEffectiveOptions()
    {
        // Clone options to avoid modifying the original
        return new(Options ?? SerializerDefaults);
    }

    /// <summary>Looks up metadata for the declared type in the configured context.</summary>
    /// <typeparam name="T">The declared type.</typeparam>
    /// <param name="context">The source-generated context.</param>
    /// <returns>The metadata for the declared type.</returns>
    /// <exception cref="NotSupportedException">The context does not register the declared type.</exception>
    internal static JsonTypeInfo<T> GetTypeInfo<T>(JsonSerializerContext context) =>
        context.GetTypeInfo(typeof(T)) as JsonTypeInfo<T>
        ?? throw new NotSupportedException($"No generated JSON metadata is registered for {typeof(T)}.");
}
