// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Download tests exercising <see cref="EncryptedSqliteBlobCache"/> with a real HTTP server.</summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[InheritsTests]
public class EncryptedSqliteBlobCacheDownloadTests : BlobCacheDownloadTestsBase
{
    /// <summary>A placeholder credential used only by this test class.</summary>
    private static readonly string PlaceholderPassword = Utility.CreateRandomSecret();

    /// <inheritdoc/>
    protected override IBlobCache CreateBlobCache(string path, ISerializer serializer)
    {
        var dbPath = Path.Combine(path, $"encrypted_blob{Guid.NewGuid()}.db");
        return new EncryptedSqliteBlobCache(dbPath, PlaceholderPassword, serializer, ImmediateSequencer.Instance);
    }
}
