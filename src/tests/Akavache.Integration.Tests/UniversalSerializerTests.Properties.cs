// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for the fallback registry and alternative key reads.</summary>
public partial class UniversalSerializerTests
{
    /// <summary>Registration and lookup samples run serially because the registry is shared.</summary>
    private const int RegistryIterations = 24;

    /// <summary>Maximum arbitrary input length passed to the fallback.</summary>
    private const int MaxMalformedInput = 64;

    /// <summary>Alternative lists are cached for the excluded type and rebuilt on registration.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task AlternativeSerializersShouldExcludeTheCurrentPrimary() =>
        Gen.Bool.SampleAsync(
            AssertRegistryAsync,
            iter: RegistryIterations,
            threads: 1);

    /// <summary>Legacy key lookup returns the earliest matching value in cache order.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task AlternativeReadShouldUseTheFirstMatchingKey() =>
        Gen.Select(Gen.Int, Gen.Bool).SampleAsync(async static parts =>
        {
            var (value, reverse) = parts;
            var serializer = new SystemJsonSerializer();
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, serializer);
            var first = reverse ? "b___key" : "a___key";
            var second = reverse ? "a___key" : "b___key";
            var expected = $"value {value}";

            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert("other-key", serializer.Serialize("wrong")))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert(first, serializer.Serialize(expected)))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert(second, serializer.Serialize("later")))).IsNull();
            await Assert.That(await UniversalSerializer.TryFindDataWithAlternativeKeysAsync<string>(cache, "key", serializer)).IsEqualTo(expected);
            await Assert.That(await UniversalSerializer.TryFindDataWithAlternativeKeysAsync<string>(cache, "absent", serializer)).IsNull();
        });

    /// <summary>Registered JSON and BSON serializers can read a model written by the other format.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task RegisteredFormatsShouldReadTheSameValue() =>
        Gen.Select(Gen.String.AlphaNumeric, Gen.Int, Gen.Bool).SampleAsync(
            AssertCrossFormatAsync,
            iter: RegistryIterations,
            threads: 1);

    /// <summary>Corrupt bytes do not propagate exceptions through the fallback chain.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task FallbackShouldContainInvalidPayloads() =>
        Gen.Select(Gen.Byte.Array[0, MaxMalformedInput], Gen.Bool, Gen.OneOf<DateTimeKind?>(null, DateTimeKind.Utc, DateTimeKind.Local, DateTimeKind.Unspecified))
            .SampleAsync(async static parts =>
            {
                var (bytes, bson, kind) = parts;
                ISerializer serializer = bson ? new SystemJsonBsonSerializer() : new SystemJsonSerializer();
                await Assert.That(() => UniversalSerializer.Deserialize<DateTime>(bytes, serializer, kind)).ThrowsNothing();
                await Assert.That(() => UniversalSerializer.Deserialize<SerializerTestModel>(bytes, serializer, kind)).ThrowsNothing();
            });

    /// <summary>Exercises two different primaries and a registry change within one sample.</summary>
    /// <param name="reverse">Whether to invert the order of the calls.</param>
    /// <returns>A task.</returns>
    private static async Task AssertRegistryAsync(bool reverse)
    {
        UniversalSerializer.ResetCaches();
        try
        {
            UniversalSerializer.RegisterSerializer(static () => new SystemJsonSerializer());
            UniversalSerializer.RegisterSerializer(static () => new NewtonsoftSerializer());
            UniversalSerializer.RegisterSerializer(static () => throw new InvalidOperationException("factory failed"));
            ISerializer[] primaries = reverse ? [new NewtonsoftSerializer(), new SystemJsonSerializer()] : [new SystemJsonSerializer(), new NewtonsoftSerializer()];
            foreach (var primary in primaries)
            {
                var alternatives = UniversalSerializer.GetOrCreateAlternativeSerializers(primary);
                await Assert.That(alternatives.Count).IsEqualTo(1);
                await Assert.That(alternatives[0].GetType()).IsNotEqualTo(primary.GetType());
            }

            UniversalSerializer.RegisterSerializer(static () => new SystemJsonBsonSerializer());
            var updated = UniversalSerializer.GetOrCreateAlternativeSerializers(primaries[0]);
            await Assert.That(updated.Exists(static serializer => serializer is SystemJsonBsonSerializer)).IsTrue();
        }
        finally
        {
            UniversalSerializer.ResetCaches();
        }
    }

    /// <summary>Exercises the fallback against a generated model in either format.</summary>
    /// <param name="sample">The generated model and which format writes it.</param>
    /// <returns>A task.</returns>
    private static async Task AssertCrossFormatAsync((string Name, int Value, bool Bson) sample)
    {
        UniversalSerializer.ResetCaches();
        try
        {
            UniversalSerializer.RegisterSerializer(static () => new SystemJsonSerializer());
            UniversalSerializer.RegisterSerializer(static () => new SystemJsonBsonSerializer());
            var json = new SystemJsonSerializer();
            var bson = new SystemJsonBsonSerializer();
            ISerializer writer = sample.Bson ? bson : json;
            ISerializer reader = sample.Bson ? json : bson;
            var model = new SerializerTestModel { Name = sample.Name, Value = sample.Value };
            var bytes = UniversalSerializer.Serialize(model, writer);
            var actual = UniversalSerializer.Deserialize<SerializerTestModel>(bytes, reader);

            await Assert.That(actual).IsNotNull();
            await Assert.That((actual!.Name, actual.Value)).IsEqualTo((sample.Name, sample.Value));
            await Assert.That(UniversalSerializer.Serialize<SerializerTestModel?>(null, writer)).IsEmpty();
            await Assert.That(UniversalSerializer.Deserialize<SerializerTestModel>([], reader)).IsNull();
        }
        finally
        {
            UniversalSerializer.ResetCaches();
        }
    }
}
