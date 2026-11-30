// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for comparison guard boundaries.</summary>
public class ArgumentValidationTests
{
    /// <summary>Samples equal, adjacent or arbitrary integers, including numeric limits.</summary>
    private static readonly Gen<int> BoundaryInt = Gen.OneOf(Gen.Int, Gen.OneOf(int.MinValue, -1, 0, 1, int.MaxValue));

    /// <summary>The guards throw exactly when the corresponding comparison is true.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task NumericGuardsShouldMatchComparisons() =>
        Gen.Select(BoundaryInt, BoundaryInt, Gen.Bool).SampleAsync(async static parts =>
        {
            var (first, second, same) = parts;
            var other = same ? first : second;
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfGreaterThan(first, other), first > other);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfGreaterThanOrEqual(first, other), first >= other);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfLessThan(first, other), first < other);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfLessThanOrEqual((long)first, other), first <= other);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfEqual(first, other), first == other);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfNotEqual(first, other), first != other);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfNegative(first), first < 0);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfZero(first), first == 0);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfNegativeOrZero(first), first <= 0);
        });

    /// <summary>Generic comparison guards use the ordering for long integers and date instants.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task GenericGuardsShouldUseTheInputTypeOrdering() =>
        Gen.Select(Gen.Long, Gen.Long, BoundaryInt, BoundaryInt).SampleAsync(async static parts =>
        {
            var (first, second, from, to) = parts;
            var earlier = DateTimeOffset.UnixEpoch.AddSeconds(from);
            var later = DateTimeOffset.UnixEpoch.AddSeconds(to).ToOffset(TimeSpan.FromMinutes(1));

            await CheckGuardAsync(() => ArgumentValidation.ThrowIfGreaterThan(first, second), first > second);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfLessThanOrEqual(first, second), first <= second);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfGreaterThanOrEqual(earlier, later), from >= to);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfLessThan(earlier, later), from < to);
            await CheckGuardAsync(() => ArgumentValidation.ThrowIfEqual(earlier, later), from == to);
        });

    /// <summary>Asserts the expected outcome of one comparison guard.</summary>
    /// <param name="guard">The guard to run.</param>
    /// <param name="shouldThrow">Whether the comparison requires rejection.</param>
    /// <returns>A task.</returns>
    private static async Task CheckGuardAsync(Action guard, bool shouldThrow)
    {
        if (shouldThrow)
        {
            await Assert.That(guard).Throws<ArgumentOutOfRangeException>();
        }
        else
        {
            await Assert.That(guard).ThrowsNothing();
        }
    }
}
