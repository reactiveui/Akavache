// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for directory paths used by the cache builder.</summary>
public class AkavacheBuilderExtensionsTests
{
    /// <summary>Maximum generated depth and segment length.</summary>
    private const int MaxDepth = 8;

    /// <summary>Root and normalized components reconstruct the original directory path.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task SplitFullPathShouldRoundTripNormalizedDirectories() =>
        Gen.Select(Gen.Char['a', 'z'].Array[1, MaxDepth].Select(static chars => new string(chars)).Array[1, MaxDepth], Gen.Bool)
            .SampleAsync(async static sample =>
            {
                var (segments, absolute) = sample;
                var relative = Path.Combine(segments);
                var directory = new DirectoryInfo(absolute ? Path.Combine(Path.GetTempPath(), relative) : relative);
                var parts = directory.SplitFullPath().ToArray();

                await Assert.That(parts[0]).IsEqualTo(Path.GetPathRoot(directory.FullName));
                await Assert.That(parts.Skip(1).All(static part => !part.Contains(Path.DirectorySeparatorChar) && !part.Contains(Path.AltDirectorySeparatorChar))).IsTrue();
                await Assert.That(Path.Combine(parts)).IsEqualTo(Path.TrimEndingDirectorySeparator(directory.FullName));
            });
}
