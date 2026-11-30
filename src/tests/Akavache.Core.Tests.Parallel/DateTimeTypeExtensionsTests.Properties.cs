// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for the date type classifiers.</summary>
public class DateTimeTypeExtensionsTests
{
    /// <summary>Nullable forms classify the same as their underlying type, but arrays do not.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task DateClassificationShouldMatchItsUnderlyingType() =>
        Gen.OneOf(typeof(DateTime), typeof(DateTime?), typeof(DateTimeOffset), typeof(DateTimeOffset?), typeof(DateTime[]), typeof(int), typeof(int?), typeof(string))
            .SampleAsync(async static type =>
            {
                var underlying = Nullable.GetUnderlyingType(type) ?? type;
                await Assert.That(type.IsDateTime()).IsEqualTo(underlying == typeof(DateTime));
                await Assert.That(type.IsDateTimeOrDateTimeOffset()).IsEqualTo(underlying == typeof(DateTime) || underlying == typeof(DateTimeOffset));
            });
}
