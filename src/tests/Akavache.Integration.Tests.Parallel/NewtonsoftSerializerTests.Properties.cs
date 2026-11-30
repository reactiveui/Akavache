// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for Newtonsoft JSON and BSON interoperability.</summary>
public partial class NewtonsoftSerializerTests
{
    /// <summary>Maximum arbitrary buffer length.</summary>
    private const int MaxRandomBytes = 64;

    /// <summary>All Newtonsoft modes preserve simple models and read BSON written by System.Text.Json.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task NewtonsoftShouldRoundTripAndShareTheBsonFormat() =>
        Gen.Select(SystemJsonSerializerTests.PropertyText.Null(), Gen.Int).SampleAsync(async static parts =>
        {
            var bson = new SystemJsonBsonSerializer();
            var model = new SerializerTestModel { Name = parts.Item1, Value = parts.Item2 };
            NewtonsoftSerializer[] serializers = [new(), new() { UseBsonFormat = true }, new NewtonsoftBsonSerializer()];
            var bytes = bson.Serialize(model);
            foreach (var serializer in serializers)
            {
                var own = serializer.Deserialize<SerializerTestModel>(serializer.Serialize(model));
                var shared = serializer.Deserialize<SerializerTestModel>(bytes);
                await Assert.That(own).IsNotNull();
                await Assert.That(shared).IsNotNull();
                await Assert.That((own!.Name, own.Value)).IsEqualTo(parts);
                await Assert.That((shared!.Name, shared.Value)).IsEqualTo(parts);
                var other = bson.Deserialize<SerializerTestModel>(serializer.Serialize(model));
                await Assert.That(other).IsNotNull();
                await Assert.That((other!.Name, other.Value)).IsEqualTo(parts);
            }
        });

    /// <summary>Arbitrary bytes do not throw in either mode or disagree with the other BSON classifier.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task NewtonsoftShouldTolerateMalformedBuffers() =>
        Gen.Byte.Array[0, MaxRandomBytes].SampleAsync(async static data =>
        {
            await Assert.That(() => new NewtonsoftSerializer().Deserialize<SerializerTestModel>(data)).ThrowsNothing();
            await Assert.That(() => new NewtonsoftBsonSerializer().Deserialize<int>(data)).ThrowsNothing();
            await Assert.That(NewtonsoftSerializer.IsPotentialBsonData(data)).IsEqualTo(SystemJsonBsonSerializer.IsPotentialBsonData(data));
        });
}
