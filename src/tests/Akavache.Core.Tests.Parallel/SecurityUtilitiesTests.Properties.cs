// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for cache names and lexical path containment.</summary>
public partial class SecurityUtilitiesTests
{
    /// <summary>Maximum number of fragments in a generated name or path.</summary>
    private const int MaxPathFragments = 10;

    /// <summary>Generates names with path separators, dots, Unicode and control characters.</summary>
    private static readonly Gen<string> NameGen =
        Gen.OneOf("a", "0", "資料", ".", "/", "\\", ":", "*", "?", "\0", " ", "\t", "COM1", "NUL")
            .Array[0, MaxPathFragments].Select(string.Concat);

    /// <summary>Accepted names are normalized path components and database names follow the same rules.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task AcceptedCacheAndApplicationNamesShouldBeSafeComponents() =>
        NameGen.SampleAsync(async static name =>
        {
            await CheckNameAsync(name, application: true);
            await CheckNameAsync(name, application: false);
        });

    /// <summary>Windows device names remain reserved with mixed case and file extensions.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task ReservedDeviceNamesShouldStayReservedWithExtensions() =>
        Gen.Select(Gen.OneOf("con", "PRN", "AuX", "nUl", "COM1", "lpt9"), Gen.Char['a', 'z'].Array[1, MaxPathFragments])
            .SampleAsync(async static sample =>
            {
                var name = $"{sample.Item1}.{new string(sample.Item2)}";
                await Assert.That(SecurityUtilities.IsReservedSystemName(name)).IsTrue();
                await Assert.That(() => SecurityUtilities.ValidateCacheName(name)).Throws<ArgumentException>();
            });

    /// <summary>Case is not folded when checking containment on Unix.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task PathContainmentShouldRespectPlatformCaseRules() =>
        Gen.Char['a', 'z'].Array[1, MaxPathFragments].SampleAsync(async static name =>
        {
            var directory = new string(name);
            var root = Path.GetTempPath();
            var path = Path.Combine(root, directory);
            var other = Path.Combine(root, directory.ToUpperInvariant(), "child");

            if (OperatingSystem.IsWindows())
            {
                await Assert.That(SecurityUtilities.SafePathCombine(path, other)).IsEqualTo(other);
            }
            else
            {
                await Assert.That(() => SecurityUtilities.SafePathCombine(path, other)).Throws<ArgumentException>();
            }
        });

    /// <summary>A root or a base with an existing trailing separator still accepts descendants.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task TrailingSeparatorShouldNotChangeContainment() =>
        Gen.Char['a', 'z'].Array[1, MaxPathFragments].SampleAsync(async static name =>
        {
            var child = new string(name);
            var basePath = Path.GetTempPath();
            var root = Path.GetPathRoot(basePath)!;
            await Assert.That(SecurityUtilities.SafePathCombine(basePath, child)).IsEqualTo(Path.Combine(basePath, child));
            await Assert.That(SecurityUtilities.SafePathCombine(root, child)).IsEqualTo(Path.Combine(root, child));
        });

    /// <summary>Checks the shape of a normalized name, or verifies consistent rejection.</summary>
    /// <param name="name">The generated name.</param>
    /// <param name="application">Whether to apply application-name rules.</param>
    /// <returns>A task.</returns>
    private static async Task CheckNameAsync(string name, bool application)
    {
        string result;
        try
        {
            result = application ? SecurityUtilities.ValidateApplicationName(name) : SecurityUtilities.ValidateCacheName(name);
        }
        catch (ArgumentException)
        {
            if (!application)
            {
                await Assert.That(() => SecurityUtilities.ValidateDatabaseName(name)).Throws<ArgumentException>();
            }

            return;
        }

        var invalidChars = application ? Path.GetInvalidPathChars() : Path.GetInvalidFileNameChars();
        await Assert.That(result).IsEqualTo(name.Trim());
        await Assert.That(result is [not '.', ..] && result[^1] is not ('.' or ' ')).IsTrue();
        await Assert.That(result.IndexOfAny(invalidChars)).IsEqualTo(-1);
        await Assert.That(result.Contains("..") || result.Contains('/') || result.Contains('\\')).IsFalse();
        if (application)
        {
            return;
        }

        await Assert.That(SecurityUtilities.ValidateDatabaseName(name)).IsEqualTo(result);
        var basePath = Path.GetTempPath();
        await Assert.That(SecurityUtilities.SafePathCombine(basePath, $"{result}.db")).IsEqualTo(Path.Combine(basePath, $"{result}.db"));
    }
}
