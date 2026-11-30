// Copyright (c) 2019-2026 ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.IO.IsolatedStorage;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Helpers;
#else
namespace Akavache.Helpers;
#endif

/// <summary>Internal extension members for <see cref="IsolatedStorageFile"/>.</summary>
internal static class IsolatedStorageFileExtensions
{
    /// <summary>Gets the folder names the runtime keeps isolated storage in: desktop uses the first, Android, iOS and Mac Catalyst the second.</summary>
    private static string[] StoreDirectoryNames => ["IsolatedStorage", ".isolated-storage"];

    /// <summary>Gets the special folders the runtime keeps isolated storage under: user, roaming and machine scope.</summary>
    private static Environment.SpecialFolder[] StoreParentFolders =>
    [
        Environment.SpecialFolder.LocalApplicationData,
        Environment.SpecialFolder.ApplicationData,
        Environment.SpecialFolder.CommonApplicationData,
    ];

    /// <summary>Gets every folder the runtime may keep isolated storage in, across desktop and mobile layouts.</summary>
    private static string[] StoreRoots
    {
        get
        {
            var parents = StoreParentFolders;
            var names = StoreDirectoryNames;
            var roots = new string[parents.Length * names.Length];
            var index = 0;
            foreach (var parent in parents)
            {
                var parentPath = Environment.GetFolderPath(parent);
                foreach (var name in names)
                {
                    roots[index] = Path.Combine(parentPath, name);
                    index++;
                }
            }

            return roots;
        }
    }

    /// <summary>Extension members for <see cref="IsolatedStorageFile"/>.</summary>
    /// <param name="isoStore">The opened isolated storage store.</param>
    extension(IsolatedStorageFile isoStore)
    {
        /// <summary>
        /// Resolves the physical directory backing <paramref name="cacheName"/> inside an isolated
        /// storage store, creating it when absent. Returns <c>null</c> when the store cannot be read
        /// or written, which is the caller's signal to fall back to the local application data path.
        /// </summary>
        /// <param name="applicationName">The already-validated application name segment.</param>
        /// <param name="cacheName">The already-validated cache name segment.</param>
        /// <returns>The physical cache directory, or <c>null</c> when isolated storage is unusable.</returns>
        [ExcludeFromCodeCoverage]
        internal string? ResolveIsolatedCachePath(string applicationName, string cacheName)
        {
            try
            {
                var isoPath = Path.Combine(applicationName, cacheName);

                // Ensure the directory exists
                if (!isoStore.DirectoryExists(isoPath))
                {
                    isoStore.CreateDirectory(isoPath);
                }

                if (!isoStore.DirectoryExists(isoPath))
                {
                    return null;
                }

                _ = isoStore.GetDirectoryNames(isoPath);

                // IsolatedStorageFile exposes no public member for its physical location, so write a
                // uniquely named marker through the store and find where it landed on disk.
                var markerName = $"{Guid.NewGuid():N}.marker";
                var markerPath = Path.Combine(isoPath, markerName);
                isoStore.CreateFile(markerPath).Dispose();
                try
                {
                    return StoreRoots.FindMarkerDirectory(markerName);
                }
                finally
                {
                    isoStore.DeleteFile(markerPath);
                }
            }
            catch (Exception ex) when (ex is IsolatedStorageException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                // The store can be unavailable, read-only, or already disposed on this platform, in
                // which case the caller falls back to the local application data path
                return null;
            }
        }
    }

    /// <summary>Extension members for a list of isolated storage root folders.</summary>
    /// <param name="roots">The isolated storage root folders to search, in order.</param>
    extension(string[] roots)
    {
        /// <summary>Searches the roots for the directory holding the named marker file.</summary>
        /// <param name="markerName">The unique marker file name written through the store.</param>
        /// <returns>The directory containing the marker, or <c>null</c> when it is not found.</returns>
        internal string? FindMarkerDirectory(string markerName)
        {
            foreach (var root in roots)
            {
                if (!Directory.Exists(root))
                {
                    continue;
                }

                using var matches = Directory.EnumerateFiles(root, markerName, SearchOption.AllDirectories).GetEnumerator();
                if (matches.MoveNext())
                {
                    return Path.GetDirectoryName(matches.Current);
                }
            }

            return null;
        }
    }
}
