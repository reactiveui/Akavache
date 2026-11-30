// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for date kinds and integer-tick serialization.</summary>
public class NewtonsoftDateTimeTickConverterTests
{
    /// <summary>UTC anchor away from the timestamp limits.</summary>
    private static readonly DateTime PropertyEpoch = new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Known date kinds preserve the instant, and unspecified dates preserve their stored ticks.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task DateRoundTripShouldPreserveTheStoredInstant() =>
        Gen.Select(Gen.Int, Gen.OneOf(DateTimeKind.Utc, DateTimeKind.Local, DateTimeKind.Unspecified)).SampleAsync(async static parts =>
        {
            var (seconds, originalKind) = parts;
            var utc = PropertyEpoch.AddSeconds(seconds);
            var source = originalKind == DateTimeKind.Local ? utc.ToLocalTime() : DateTime.SpecifyKind(utc, originalKind);
            DateTimeKind?[] targetKinds = [null, DateTimeKind.Utc, DateTimeKind.Local, DateTimeKind.Unspecified];
            foreach (var target in targetKinds)
            {
                var converter = new NewtonsoftDateTimeTickConverter(target);
                var json = Newtonsoft.Json.JsonConvert.SerializeObject(source, converter);
                var actual = Newtonsoft.Json.JsonConvert.DeserializeObject<DateTime>(json, converter);
                var expectedKind = target ?? DateTimeKind.Utc;
                await Assert.That(actual.Kind).IsEqualTo(expectedKind);
                var expected = expectedKind == DateTimeKind.Local ? utc.ToLocalTime() : DateTime.SpecifyKind(utc, expectedKind);
                await Assert.That(actual).IsEqualTo(expected);
            }
        });
}
