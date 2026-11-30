// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for the type names used as legacy cache prefixes.</summary>
public partial class KeyMetadataTests
{
    /// <summary>Cache key prefixes match reflection for generic, nested and array types.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task CacheTypeNamesShouldMatchReflection() =>
        Gen.OneOf(typeof(int), typeof(string[]), typeof(Dictionary<string, int>), typeof(Environment.SpecialFolder), typeof(List<>).GetGenericArguments()[0])
            .SampleAsync(async static type =>
            {
                await Assert.That(KeyMetadata.BuildFullName(type)).IsEqualTo(type.FullName ?? type.Name);
                await Assert.That(KeyMetadata.BuildAssemblyQualifiedShortName(type)).IsEqualTo($"{type.Assembly.GetName().Name}.{type.Name}");
            });
}
