// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for BSON encoding, fallback and corrupt input.</summary>
public partial class SystemJsonBsonSerializerTests
{
    /// <summary>Maximum number of arbitrary bytes fed to the decoder.</summary>
    private const int MaxCorruptLength = 64;

    /// <summary>Offset of a BSON element type byte after the length prefix.</summary>
    private const int BsonTypeOffset = sizeof(int);

    /// <summary>Smallest Date field value recognized by the tick normalizer.</summary>
    private const long FirstRecognizedTicks = 100_000_000_000_000;

    /// <summary>Scale used to make generated weights fractional without rounding the input bits.</summary>
    private const int WeightExponent = -4;

    /// <summary>UTC anchor away from minimum and maximum dates.</summary>
    private static readonly DateTime PropertyDate = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>BSON and JSON fallback preserve the same generated payload.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BsonShouldRoundTripModelsAndReadJsonFallback() =>
        Gen.Select(SystemJsonSerializerTests.PropertyText.Null(), Gen.Int).SampleAsync(async static parts =>
        {
            var bson = new SystemJsonBsonSerializer();
            var json = new SystemJsonSerializer();
            var model = new SerializerTestModel { Name = parts.Item1, Value = parts.Item2 };
            var metadata = SerializerTestContext.Default.SerializerTestModel;
            var bsonBytes = bson.Serialize(model);
            var jsonBytes = json.Serialize(model);
            await Assert.That(SystemJsonBsonSerializer.IsPotentialBsonData(bsonBytes)).IsTrue();
            await Assert.That(SystemJsonBsonSerializer.IsPotentialBsonData(jsonBytes)).IsFalse();

            var roundTrip = bson.Deserialize<SerializerTestModel>(bsonBytes);
            var fallback = bson.Deserialize<SerializerTestModel>(jsonBytes);
            var generated = bson.Deserialize(bson.Serialize(model, metadata), metadata);

            await Assert.That(roundTrip).IsNotNull();
            await Assert.That(fallback).IsNotNull();
            await Assert.That(generated).IsNotNull();
            await Assert.That((roundTrip!.Name, roundTrip.Value)).IsEqualTo(parts);
            await Assert.That((fallback!.Name, fallback.Value)).IsEqualTo(parts);
            await Assert.That((generated!.Name, generated.Value)).IsEqualTo(parts);
            await Assert.That(() => ((ISerializer)new NewtonsoftSerializer()).Serialize(model, metadata)).Throws<NotSupportedException>();
        });

    /// <summary>JSON and BSON preserve nested collections and scalar fields together.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BothFormatsShouldRoundTripNestedRecords() =>
        Gen.Select(Gen.Int, Gen.Long, Gen.Bool, SystemJsonSerializerTests.PropertyText.Null()).SampleAsync(async static parts =>
        {
            const string group = "items";
            var (number, large, enabled, text) = parts;
            var nested = new SerializerTestModel { Name = text, Value = number };
            var envelope = new PropertyEnvelope(
                large,
                Math.ScaleB(number, WeightExponent),
                enabled,
                new Guid(number, 0, 0, new byte[8]),
                new DateTimeOffset(PropertyDate.AddMilliseconds(number)),
                enabled ? number : null,
                new Dictionary<string, List<SerializerTestModel>>(StringComparer.Ordinal) { [group] = [nested] });
            ISerializer[] formats = [new SystemJsonSerializer(), new SystemJsonBsonSerializer()];
            foreach (var format in formats)
            {
                var actual = format.Deserialize<PropertyEnvelope>(format.Serialize(envelope));
                await Assert.That(actual).IsNotNull();
                await Assert.That(actual! with { Groups = envelope.Groups }).IsEqualTo(envelope);
                var child = actual!.Groups[group].Single();
                await Assert.That((child.Name, child.Value)).IsEqualTo((text, number));
            }
        });

    /// <summary>BSON unwraps top-level primitives and preserves millisecond UTC timestamps.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BsonShouldRoundTripPrimitivesAndDates() =>
        Gen.Select(SystemJsonSerializerTests.PropertyText, Gen.Int, Gen.Bool).SampleAsync(async static parts =>
        {
            var (text, number, flag) = parts;
            var serializer = new SystemJsonBsonSerializer();
            var date = PropertyDate.AddMilliseconds(number);
            var decoded = serializer.Deserialize<DateTime>(serializer.Serialize(date));

            await Assert.That(serializer.Deserialize<string>(serializer.Serialize(text))).IsEqualTo(text);
            await Assert.That(serializer.Deserialize<int>(serializer.Serialize(number))).IsEqualTo(number);
            await Assert.That(serializer.Deserialize<bool>(serializer.Serialize(flag))).IsEqualTo(flag);
            await Assert.That(decoded.Kind).IsEqualTo(DateTimeKind.Utc);
            await Assert.That(decoded).IsEqualTo(date);
        });

    /// <summary>BSON length prefixes that resemble JSON openers still decode as BSON.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task JsonOpenerInTheLengthPrefixShouldNotHideBson() =>
        Gen.Select(Gen.OneOf((int)'[', (int)'{'), Gen.Char['a', 'z']).SampleAsync(async static parts =>
        {
            var (length, letter) = parts;
            var serializer = new SystemJsonBsonSerializer();
            var framingSize = serializer.Serialize(string.Empty).Length;
            var value = new string(letter, length - framingSize);
            var data = serializer.Serialize(value);

            await Assert.That(data.Length).IsEqualTo(length);
            await Assert.That(SystemJsonBsonSerializer.IsPotentialBsonData(data)).IsTrue();
            await Assert.That(NewtonsoftSerializer.IsPotentialBsonData(data)).IsTrue();
            await Assert.That(serializer.Deserialize<string>(data)).IsEqualTo(value);
        });

    /// <summary>Corrupt payloads do not leak parser errors to callers.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BsonDecodeShouldNotThrowForCorruptPayloads() =>
        Gen.Select(Gen.Byte.Array[0, MaxCorruptLength], Gen.Int, Gen.Byte).SampleAsync(async static parts =>
        {
            var (arbitrary, number, mutation) = parts;
            var serializer = new SystemJsonBsonSerializer();
            var valid = serializer.Serialize(number);
            var truncated = valid[..(mutation % valid.Length)];
            var invalidLength = (byte[])valid.Clone();
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(invalidLength, mutation == 0 ? int.MaxValue : -mutation);
            valid[BsonTypeOffset] ^= mutation;

            foreach (var data in new[] { arbitrary, truncated, invalidLength, valid })
            {
                await Assert.That(() => serializer.Deserialize<int>(data)).ThrowsNothing();
                await Assert.That(() => serializer.Deserialize<SerializerTestModel>(data)).ThrowsNothing();
            }
        });

    /// <summary>Rejects string and binary lengths that cannot fit in the remaining BSON data.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BsonReadersShouldRejectOversizedElements() =>
        Gen.Int[1, 512].SampleAsync(async static length =>
        {
            var systemJson = new SystemJsonBsonSerializer();
            var newtonsoft = new NewtonsoftBsonSerializer();
            var original = new string('a', length);
            var text = systemJson.Serialize(original);
            var binary = newtonsoft.Serialize(new byte[length]);

            await Assert.That(systemJson.Deserialize<string>(text)).IsEqualTo(original);
            await Assert.That(newtonsoft.Deserialize<string>(text)).IsEqualTo(original);
            await Assert.That(newtonsoft.Deserialize<byte[]>(binary)?.Length).IsEqualTo(length);

            var textLengthOffset = Array.IndexOf(text, (byte)0, BsonTypeOffset + 1) + 1;
            var binaryLengthOffset = Array.IndexOf(binary, (byte)0, BsonTypeOffset + 1) + 1;
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(text.AsSpan(textLengthOffset), int.MaxValue);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(binary.AsSpan(binaryLengthOffset), int.MaxValue);

            await Assert.That(systemJson.Deserialize<string>(text)).IsNull();
            await Assert.That(systemJson.Deserialize<byte[]>(binary)).IsNull();
            await Assert.That(newtonsoft.Deserialize<string>(text)).IsNull();
            await Assert.That(newtonsoft.Deserialize<byte[]>(binary)).IsNull();
        });

    /// <summary>Tick normalization preserves valid JSON and rounds down to millisecond precision.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task DateNormalizationShouldTruncateToMilliseconds() =>
        Gen.Long[FirstRecognizedTicks, DateTime.MaxValue.Ticks].SampleAsync(async static ticks =>
        {
            var provider = System.Globalization.CultureInfo.InvariantCulture;
            var numeric = ticks.ToString(provider);
            var json = $"{{\"Date\":{numeric}}}";
            var unrecognized = $"{{\"Other\":{numeric}}}";
            var outOfRange = $"{{\"Date\":{long.MaxValue.ToString(provider)}}}";

            using var document = System.Text.Json.JsonDocument.Parse(SystemJsonBsonSerializer.NormalizeDateTimeFormats(json));
            var date = document.RootElement.GetProperty("Date").GetDateTime();
            await Assert.That(date.Ticks).IsEqualTo(ticks - (ticks % TimeSpan.TicksPerMillisecond));
            await Assert.That(SystemJsonBsonSerializer.NormalizeDateTimeFormats(unrecognized)).IsEqualTo(unrecognized);
            await Assert.That(SystemJsonBsonSerializer.NormalizeDateTimeFormats(outOfRange)).IsEqualTo(outOfRange);
        });

    /// <summary>A record with nested lists and scalar types shared by both storage formats.</summary>
    /// <param name="Count">A 64-bit counter.</param>
    /// <param name="Weight">A finite numeric value.</param>
    /// <param name="Enabled">A flag.</param>
    /// <param name="Id">An identifier.</param>
    /// <param name="Timestamp">A timestamp.</param>
    /// <param name="Optional">An optional number.</param>
    /// <param name="Groups">The nested groups of items.</param>
    private sealed record PropertyEnvelope(
        long Count,
        double Weight,
        bool Enabled,
        Guid Id,
        DateTimeOffset Timestamp,
        int? Optional,
        Dictionary<string, List<SerializerTestModel>> Groups);
}
