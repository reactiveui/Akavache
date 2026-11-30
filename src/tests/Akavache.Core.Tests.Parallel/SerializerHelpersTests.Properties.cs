// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for the cache refresh decision.</summary>
public class SerializerHelpersTests
{
    /// <summary>Missing predicates or creation times cause refresh, otherwise the predicate decides.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task RefreshDecisionShouldUseThePredicateForKnownTimes() =>
        Gen.Select(Gen.Int, Gen.Int, Gen.Bool, Gen.Bool).SampleAsync(async static parts =>
        {
            var (created, boundary, hasTime, hasPredicate) = parts;
            var time = hasTime ? DateTimeOffset.UnixEpoch.AddSeconds(created) : (DateTimeOffset?)null;
            var cutoff = DateTimeOffset.UnixEpoch.AddSeconds(boundary);
            Func<DateTimeOffset, bool>? predicate = hasPredicate ? value => value < cutoff : null;

            var actual = SerializerHelpers.ShouldRefetchCachedValue(predicate, time);
            await Assert.That(actual).IsEqualTo(!hasTime || !hasPredicate || created < boundary);
        });
}
