// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for the ticks and offset stored for a date.</summary>
public class NewtonsoftDateTimeOffsetTickConverterTests
{
    /// <summary>Largest legal offset in minutes.</summary>
    private const int MaxOffsetMinutes = 14 * 60;

    /// <summary>A UTC starting point far enough from both timestamp limits.</summary>
    private static readonly DateTimeOffset PropertyEpoch = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>The JSON converter preserves the instant, offset and ticks, including legacy UTC ticks.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task OffsetDateShouldRoundTripExactly() =>
        Gen.Select(Gen.Int, Gen.Int[-MaxOffsetMinutes, MaxOffsetMinutes]).SampleAsync(async static parts =>
        {
            var utc = PropertyEpoch.AddTicks(parts.Item1);
            var value = utc.ToOffset(TimeSpan.FromMinutes(parts.Item2));
            var converter = NewtonsoftDateTimeOffsetTickConverter.Default;
            var json = Newtonsoft.Json.JsonConvert.SerializeObject(value, converter);
            var legacy = utc.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var decoded = Newtonsoft.Json.JsonConvert.DeserializeObject<DateTimeOffset>(json, converter);
            var legacyDecoded = Newtonsoft.Json.JsonConvert.DeserializeObject<DateTimeOffset>(legacy, converter);

            await Assert.That(decoded.EqualsExact(value)).IsTrue();
            await Assert.That(legacyDecoded.EqualsExact(utc)).IsTrue();
        });
}
