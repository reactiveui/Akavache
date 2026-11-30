// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Settings.Tests;
#else
namespace Akavache.Settings.Tests;
#endif

/// <summary>Properties for stateful dictionary insertion.</summary>
public class ConcurrentDictionaryExtensionsTests
{
    /// <summary>The stateful factory is used on a miss and is bypassed on a hit.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task StatefulGetOrAddShouldKeepTheFirstValue() =>
        Gen.Select(Gen.Int, Gen.Int).SampleAsync(async static parts =>
        {
            var (key, value) = parts;
            var dictionary = new System.Collections.Concurrent.ConcurrentDictionary<int, int>();
            var first = dictionary.GetOrAddWithState(key, static (_, state) => state, value);
            var second = dictionary.GetOrAddWithState(key, static (_, _) => throw new InvalidOperationException("already present"), value);

            await Assert.That(first).IsEqualTo(value);
            await Assert.That(second).IsEqualTo(value);
            await Assert.That(dictionary[key]).IsEqualTo(value);
        });
}
