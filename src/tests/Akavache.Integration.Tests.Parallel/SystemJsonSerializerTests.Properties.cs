// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for the System.Text.Json serializer.</summary>
public partial class SystemJsonSerializerTests
{
    /// <summary>Generates text with Unicode scalars, quotes and control characters.</summary>
    internal static readonly Gen<string> PropertyText = Gen.OneOf(
            Gen.OneOf("a", "é", "漢", "🦉", "\"", "\\", "\0", "\n", " "),
            Gen.OneOf(Gen.Int[0, 0xd7ff], Gen.Int[0xe000, 0x10ffff]).Select(char.ConvertFromUtf32))
            .Array[0, MaxPropertyTextLength].Select(string.Concat);

    /// <summary>Bound on generated string length.</summary>
    private const int MaxPropertyTextLength = 32;

    /// <summary>JSON and the supplied metadata both preserve generated nullable text and integers.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task JsonShouldRoundTripWithAndWithoutMetadata() =>
        Gen.Select(PropertyText.Null(), Gen.Int).SampleAsync(async static parts =>
        {
            var serializer = new SystemJsonSerializer();
            var model = new SerializerTestModel { Name = parts.Item1, Value = parts.Item2 };
            var metadata = SerializerTestContext.Default.SerializerTestModel;

            var reflection = serializer.Deserialize<SerializerTestModel>(serializer.Serialize(model));
            var generated = serializer.Deserialize(serializer.Serialize(model, metadata), metadata);

            await Assert.That(reflection).IsNotNull();
            await Assert.That(generated).IsNotNull();
            await Assert.That((reflection!.Name, reflection.Value)).IsEqualTo(parts);
            await Assert.That((generated!.Name, generated.Value)).IsEqualTo(parts);
        });

    /// <summary>Random input either reads as JSON or fails with a JSON exception.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task JsonDecodeShouldOnlyReportJsonErrors() =>
        Gen.Byte.Array[0, MaxPropertyTextLength].SampleAsync(async static bytes =>
        {
            try
            {
                var value = new SystemJsonSerializer().Deserialize<int?>(bytes);
                var expected = bytes.Length == 0 ? null : System.Text.Json.JsonSerializer.Deserialize<int?>(bytes);
                await Assert.That(value).IsEqualTo(expected);
            }
            catch (System.Text.Json.JsonException)
            {
                await Assert.That(() => System.Text.Json.JsonSerializer.Deserialize<int?>(bytes)).Throws<System.Text.Json.JsonException>();
            }
        });
}
