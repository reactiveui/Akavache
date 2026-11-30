// Copyright (c) 2019-2026 ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.IO.IsolatedStorage;
using System.Runtime.CompilerServices;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Tests for the isolated storage path lookup.</summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[Category("Akavache")]
public class IsolatedStorageFileExtensionsTests
{
    /// <summary>The marker file name the lookup tests search for.</summary>
    private const string MarkerName = "lookup.marker";

    /// <summary>The cache name used for the real store lookup and its cleanup.</summary>
    private const string CacheName = "cache";

    /// <summary>Verifies the lookup skips a root that does not exist and finds the marker in the next one.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FindMarkerDirectoryShouldSkipMissingRootAndFindMarker()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var missingRoot = Path.Combine(path, "missing");
            var presentRoot = Path.Combine(path, "present");
            var markerDirectory = Path.Combine(presentRoot, "store", CacheName);
            _ = Directory.CreateDirectory(markerDirectory);
            await File.WriteAllBytesAsync(Path.Combine(markerDirectory, MarkerName), []);

            var found = (new[] { missingRoot, presentRoot }).FindMarkerDirectory(MarkerName);

            await Assert.That(found).IsEqualTo(markerDirectory);
        }
    }

    /// <summary>Verifies the lookup returns null when no root holds the marker.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task FindMarkerDirectoryShouldReturnNullWhenMarkerIsAbsent()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var emptyRoot = Path.Combine(path, "empty");
            _ = Directory.CreateDirectory(emptyRoot);

            var found = (new[] { Path.Combine(path, "missing"), emptyRoot }).FindMarkerDirectory(MarkerName);

            await Assert.That(found).IsNull();
        }
    }

    /// <summary>Verifies the lookup finds the user store opened for the application on the current OS.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task ResolveIsolatedCachePathShouldFindTheUserStoreForApplication() =>
        AssertStoreResolves(static () => IsolatedStorageFile.GetUserStoreForApplication());

    /// <summary>Verifies the lookup finds the machine store opened for the application on the current OS.</summary>
    /// <returns>A task.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [Test]
    public Task ResolveIsolatedCachePathShouldFindTheMachineStoreForApplication() =>
        AssertStoreResolves(static () => IsolatedStorageFile.GetMachineStoreForApplication());

    /// <summary>Verifies the real store resolves a physical directory for a cache and removes its marker file.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ResolveIsolatedCachePathShouldFindThePhysicalCacheDirectory()
    {
        var applicationName = $"akavache-test-{Guid.NewGuid():N}";
        using var store = IsolatedStorageFile.GetUserStoreForAssembly();
        try
        {
            var resolved = store.ResolveIsolatedCachePath(applicationName, CacheName);

            using (Assert.Multiple())
            {
                await Assert.That(resolved).IsNotNull();
                await Assert.That(Directory.Exists(resolved)).IsTrue();
                await Assert.That(Directory.GetFiles(resolved!)).IsEmpty();
            }
        }
        finally
        {
            store.DeleteDirectory(Path.Combine(applicationName, CacheName));
            store.DeleteDirectory(applicationName);
        }
    }

    /// <summary>Opens a store, resolves a cache directory in it and asserts the directory exists on disk.</summary>
    /// <param name="openStore">Opens the store under test.</param>
    /// <returns>A task.</returns>
    private static async Task AssertStoreResolves(Func<IsolatedStorageFile> openStore)
    {
        IsolatedStorageFile store;
        try
        {
            store = openStore();
        }
        catch (Exception ex) when (ex is IsolatedStorageException or UnauthorizedAccessException or IOException or NotSupportedException)
        {
            // Some platforms do not offer this store, or keep it in a read-only location.
            Skip.Test($"The store is not available on this OS: {ex.Message}");
            return;
        }

        var applicationName = $"akavache-test-{Guid.NewGuid():N}";
        using (store)
        {
            try
            {
                var resolved = store.ResolveIsolatedCachePath(applicationName, CacheName);

                using (Assert.Multiple())
                {
                    await Assert.That(resolved).IsNotNull();
                    await Assert.That(Directory.Exists(resolved)).IsTrue();
                }
            }
            finally
            {
                store.DeleteDirectory(Path.Combine(applicationName, CacheName));
                store.DeleteDirectory(applicationName);
            }
        }
    }
}
