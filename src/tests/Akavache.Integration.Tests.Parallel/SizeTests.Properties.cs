// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for image size equality and ratios.</summary>
public partial class SizeTests
{
    /// <summary>Generates IEEE floating-point values, including signed zeros and special values.</summary>
    private static readonly Gen<float> PropertyDimension = Gen.OneOf(
        Gen.Int.Select(BitConverter.Int32BitsToSingle),
        Gen.OneOf(0F, -0F, float.NaN, float.NegativeInfinity, float.PositiveInfinity));

    /// <summary>Size operators agree with component equality, and the ratio handles zero height.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task SizeShouldMatchTheFloatingPointModel() =>
        Gen.Select(PropertyDimension, PropertyDimension, PropertyDimension, Gen.Bool).SampleAsync(async static parts =>
        {
            var (width, height, candidate, copy) = parts;
            var first = new Drawing.Size(width, height);
            var second = new Drawing.Size(copy ? width : candidate, height);
            var expected = copy || EqualityComparer<float>.Default.Equals(width, candidate);
            await Assert.That(first == second).IsEqualTo(expected);
            await Assert.That(first != second).IsEqualTo(!expected);
            await Assert.That(second.Equals(first)).IsEqualTo(expected);
            if (expected)
            {
                await Assert.That(first.GetHashCode()).IsEqualTo(second.GetHashCode());
            }

            await Assert.That(EqualityComparer<float>.Default.Equals(first.AspectRatio, height == 0F ? 0F : width / height)).IsTrue();
        });
}
