// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for the stateless format and key helpers in <see cref="UniversalSerializer"/>.</summary>
public class UniversalSerializerTests
{
    /// <summary>Maximum generated buffer and text length.</summary>
    private const int MaxInputLength = 64;

    /// <summary>JSON whitespace as defined by the wire format.</summary>
    private const string JsonWhitespace = " \t\n\r";

    /// <summary>JSON true literal.</summary>
    private const string TrueLiteral = "true";

    /// <summary>JSON false literal.</summary>
    private const string FalseLiteral = "false";

    /// <summary>JSON null literal.</summary>
    private const string NullLiteral = "null";

    /// <summary>Minimum BSON document size.</summary>
    private const int BsonMinimumLength = 5;

    /// <summary>BSON detection allowance for truncated input.</summary>
    private const int BsonLengthAllowance = 100;

    /// <summary>Fixed UTC start for date samples.</summary>
    private static readonly DateTime Epoch = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>JSON opener detection recognizes only JSON whitespace and valid initial tokens.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task JsonDetectionShouldMatchTheTokenModel() =>
        Gen.Select(
                Gen.Char[JsonWhitespace].Array[0, MaxInputLength],
                Gen.OneOf(string.Empty, "{", "[", "\"", "-", "0", TrueLiteral, FalseLiteral, NullLiteral, "nul", "tru"),
                Gen.Byte.Array[0, MaxInputLength])
            .SampleAsync(async static parts =>
            {
                byte[] data = [.. System.Text.Encoding.ASCII.GetBytes(new string(parts.Item1) + parts.Item2), .. parts.Item3];
                var text = System.Text.Encoding.Latin1.GetString(data);
                var trimmed = text.TrimStart(' ', '\t', '\n', '\r');
                var expected = trimmed.Length > 0 && (trimmed[0] is '{' or '[' or '"' or '-' || char.IsAsciiDigit(trimmed[0])
                    || trimmed.StartsWith(TrueLiteral, StringComparison.Ordinal)
                    || trimmed.StartsWith(FalseLiteral, StringComparison.Ordinal)
                    || trimmed.StartsWith(NullLiteral, StringComparison.Ordinal));

                await Assert.That(UniversalSerializer.SkipLeadingJsonWhitespace(data)).IsEqualTo(text.Length - trimmed.Length);
                await Assert.That(UniversalSerializer.IsPotentialJsonData(data)).IsEqualTo(expected);
            });

    /// <summary>Literal matching agrees with an ASCII byte prefix check at every valid index.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task AsciiLiteralShouldMatchTheBytePrefix() =>
        Gen.Select(Gen.Byte.Array[0, MaxInputLength], Gen.OneOf(string.Empty, TrueLiteral, FalseLiteral, NullLiteral))
            .SampleAsync(async static parts =>
            {
                var (prefix, literal) = parts;
                var literalBytes = System.Text.Encoding.ASCII.GetBytes(literal);
                byte[] data = [.. prefix, .. literalBytes];
                for (var index = 0; index <= data.Length; index++)
                {
                    await Assert.That(UniversalSerializer.StartsWithAsciiLiteral(data, index, literal)).IsEqualTo(data.AsSpan(index).StartsWith(literalBytes));
                }
            });

    /// <summary>BSON detection matches the signed little-endian length rule, including extreme prefixes.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BsonDetectionShouldMatchTheLengthModel() =>
        Gen.Select(Gen.Int[0, MaxInputLength], Gen.OneOf(Gen.Int[-1, MaxInputLength + BsonLengthAllowance], Gen.OneOf(int.MinValue, int.MaxValue)))
            .SampleAsync(async static parts =>
            {
                var (length, declared) = parts;
                var data = new byte[length];
                if (length >= sizeof(int))
                {
                    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(data, declared);
                }

                var expected = data.Length >= BsonMinimumLength && declared >= BsonMinimumLength && (long)declared - length <= BsonLengthAllowance;
                await Assert.That(UniversalSerializer.IsPotentialBsonData(data)).IsEqualTo(expected);
                await Assert.That(BsonDataHelper.IsPotentialBsonData(data)).IsEqualTo(expected);
            });

    /// <summary>Alternative lookup preserves the order of exact keys and legacy separator-delimited keys.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task KeyCandidatesShouldExcludeUnrelatedSuffixes() =>
        Gen.Select(Gen.Char['a', 'z'].Array[1, MaxInputLength], Gen.Int[0, MaxInputLength])
            .SampleAsync(async static parts =>
            {
                var key = new string(parts.Item1);
                var legacy = $"legacy___{key}";
                var candidates = new[] { $"unrelated-{key}", legacy, key, $"{key}-other" };
                var offset = parts.Item2 % candidates.Length;
                string[] ordered = [.. candidates.Skip(offset), .. candidates.Take(offset)];
                var expected = ordered.Where(candidate => candidate == key || candidate == legacy);

                await Assert.That(UniversalSerializer.FindKeyCandidates<int>(ordered, key).SequenceEqual(expected)).IsTrue();
            });

    /// <summary>Basic JSON fallback reads numbers, booleans and literal quoted text.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task BasicJsonShouldReadItsSupportedPrimitives() =>
        Gen.Select(Gen.Int, Gen.Bool, Gen.Char['a', 'z'].Array[0, MaxInputLength], Gen.Byte.Array[0, MaxInputLength])
            .SampleAsync(async static parts =>
            {
                var (number, flag, letters, bytes) = parts;
                var text = new string(letters);
                var encoding = System.Text.Encoding.UTF8;
                await Assert.That(UniversalSerializer.TryBasicJsonDeserialization<int>(encoding.GetBytes(number.ToString(System.Globalization.CultureInfo.InvariantCulture)))).IsEqualTo(number);
                await Assert.That(UniversalSerializer.TryBasicJsonDeserialization<bool>(encoding.GetBytes(flag ? TrueLiteral : FalseLiteral))).IsEqualTo(flag);
                await Assert.That(UniversalSerializer.TryBasicJsonDeserialization<string>(encoding.GetBytes($"\"{text}\""))).IsEqualTo(text);
                await Assert.That(() => UniversalSerializer.TryBasicJsonDeserialization<int>(bytes)).ThrowsNothing();
            });

    /// <summary>Changing UTC or local date kinds keeps the original instant; unrelated values pass through.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task DateHelpersShouldPreserveTheInstant() =>
        Gen.Select(Gen.Int, Gen.Bool, Gen.Byte.Array[0, MaxInputLength])
            .SampleAsync(async static parts =>
            {
                var (seconds, asLocal, bytes) = parts;
                var date = Epoch.AddSeconds(seconds);
                var kind = asLocal ? DateTimeKind.Local : DateTimeKind.Utc;
                var converted = UniversalSerializer.CoerceBsonDateTime(date, bytes, kind);
                await Assert.That(converted.Kind).IsEqualTo(kind);
                await Assert.That(converted.ToUniversalTime()).IsEqualTo(date);
                await Assert.That(UniversalSerializer.PreprocessDateTimeForSerialization(date, new SystemJsonSerializer(), null)).IsEqualTo(date);
                await Assert.That(UniversalSerializer.ApplyCrossSerializerDateTimeHandling(seconds, bytes, kind)).IsEqualTo(seconds);
            });
}
