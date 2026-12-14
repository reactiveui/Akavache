// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Error handling scenarios for Sqlite and Encrypted caches.</summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[Category("Sqlite")]
public class SqliteErrorHandlingTests
{
    /// <summary>A placeholder credential used only by this test class.</summary>
    private static readonly string FirstPassword = Utility.CreateRandomSecret();

    /// <summary>A second placeholder credential used only by this test class.</summary>
    private static readonly string SecondPassword = Utility.CreateRandomSecret();

    /// <summary>Wrong password should cause failure on read attempt.</summary>
    /// <returns>A task representing the async test.</returns>
    [Test]
    public async Task EncryptedSqliteBlobCache_InvalidPassword_FailsGracefully()
    {
        using var dir = Utility.WithEmptyDirectory(out var tempDir);
        SystemJsonSerializer serializer = new();
        var path = Path.Combine(tempDir, "enc.db");

        using (EncryptedSqliteBlobCache cache = new(path, FirstPassword, serializer, ImmediateSequencer.Instance))
        {
            byte[] payload = [1, 2, 3];
            cache.Insert("key", payload).WaitForCompletion();
            cache.Flush().WaitForCompletion();
        }

        // Opening with the wrong key fail-fasts during construction — the
        // first PRAGMA after sqlite3_open reads the header page and surfaces
        // SQLITE_NOTADB as AkavacheSqliteException.
        Exception? ex = null;
        try
        {
            using EncryptedSqliteBlobCache cache2 = new(path, SecondPassword, serializer, ImmediateSequencer.Instance);
            var error = cache2.Get("key").WaitForError();
            if (error is not null)
            {
                throw error;
            }
        }
        catch (Exception e)
        {
            ex = e;
        }

        await Assert.That(ex).IsNotNull();
    }

    /// <summary>Plain sqlite binary roundtrip.</summary>
    /// <returns>A task representing the async test.</returns>
    [Test]
    public async Task SqliteBlobCache_InsertAndRetrieveBinary()
    {
        using var dir = Utility.WithEmptyDirectory(out var tempDir);
        SystemJsonSerializer serializer = new();
        var path = Path.Combine(tempDir, "plain.db");

        using SqliteBlobCache cache = new(path, serializer, ImmediateSequencer.Instance);
        byte[] data = [10, 20, 30, 40];
        cache.Insert("bin", data).WaitForCompletion();

        var fetched = cache.Get("bin").WaitForValue();
        await Assert.That(fetched).IsEquivalentTo(data);
    }
}
