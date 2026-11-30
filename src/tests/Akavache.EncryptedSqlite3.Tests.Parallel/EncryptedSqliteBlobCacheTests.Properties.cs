// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Property tests for passwords used to open an encrypted cache.</summary>
public partial class EncryptedSqliteBlobCacheTests
{
    /// <summary>Number of samples for properties that open real encrypted files.</summary>
    private const int PasswordIterations = 16;

    /// <summary>Maximum number of fragments in a generated password.</summary>
    private const int MaxPasswordFragments = 32;

    /// <summary>Generates nonempty passwords containing quoted, Unicode and whitespace text.</summary>
    private static readonly Gen<string> PasswordGen =
        Gen.OneOf("'", "\"", "\\", ";", "--", " ", "\t", "é", "漢", "🗝", "a")
            .Array[1, MaxPasswordFragments].Select(string.Concat);

    /// <summary>Generated passwords reopen the same database and a different password cannot read it.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task PasswordShouldRoundTripWithoutAffectingTheSchema() =>
        PasswordGen.SampleAsync(
            AssertPasswordRoundTripAsync,
            iter: PasswordIterations);

    /// <summary>A NUL in a password is rejected before a database file is opened.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task PasswordWithNulShouldBeRejectedBeforeOpen() =>
        Gen.Select(PasswordGen, PasswordGen).SampleAsync(
            AssertNulRejectedAsync,
            iter: PasswordIterations);

    /// <summary>Without a password, the low-level connection produces a plain SQLite file.</summary>
    /// <param name="cancellationToken">The test cancellation token.</param>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task MissingPasswordShouldProduceAPlainDatabase(CancellationToken cancellationToken) =>
        Gen.Bool.SampleAsync(
            empty => AssertPlainFileAsync(empty, cancellationToken),
            iter: PasswordIterations);

    /// <summary>Creates, opens and reads an encrypted database using the generated password.</summary>
    /// <param name="password">The generated password.</param>
    /// <returns>A task.</returns>
    private static async Task AssertPasswordRoundTripAsync(string password)
    {
        using var directory = Utility.WithEmptyDirectory(out var path);
        var file = Path.Combine(path, "password.db");
        var serializer = new SystemJsonSerializer();
        using (var cache = new EncryptedSqliteBlobCache(file, password, serializer, ImmediateSequencer.Instance))
        {
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert("key", RoundTripPayload))).IsNull();
        }

        using (var cache = new EncryptedSqliteBlobCache(file, password, serializer, ImmediateSequencer.Instance))
        {
            var data = await RecordingObserver<byte[]?>.CollectAsync(cache.Get("key"));
            await Assert.That(data[0]).IsEquivalentTo(RoundTripPayload);
        }

        await Assert.That(() =>
        {
            using var cache = new EncryptedSqliteBlobCache(file, $"{password}x", serializer, ImmediateSequencer.Instance);
        }).Throws<AkavacheSqliteException>();
    }

    /// <summary>Asserts that embedded NUL is not accepted as part of the password.</summary>
    /// <param name="parts">The text before and after the NUL.</param>
    /// <returns>A task.</returns>
    private static async Task AssertNulRejectedAsync((string First, string Second) parts)
    {
        using var directory = Utility.WithEmptyDirectory(out var path);
        var file = Path.Combine(path, "password.db");
        await Assert.That(() =>
        {
            using var cache = new EncryptedSqliteBlobCache(file, $"{parts.First}\0{parts.Second}", new SystemJsonSerializer(), ImmediateSequencer.Instance);
        }).Throws<ArgumentException>();
        await Assert.That(File.Exists(file)).IsFalse();
    }

    /// <summary>Creates a file with no key and validates the standard SQLite header.</summary>
    /// <param name="empty">Whether to pass an empty password rather than null.</param>
    /// <param name="cancellationToken">The test cancellation token.</param>
    /// <returns>A task.</returns>
    private static async Task AssertPlainFileAsync(bool empty, CancellationToken cancellationToken)
    {
        using var directory = Utility.WithEmptyDirectory(out var path);
        var file = Path.Combine(path, "plain.db");
        using (var cache = new EncryptedSqliteBlobCache(
            SqlitePclRawConnection.Create(file, empty ? string.Empty : null, readOnly: false),
            new SystemJsonSerializer(),
            ImmediateSequencer.Instance))
        {
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.Insert("key", RoundTripPayload))).IsNull();
        }

        var bytes = await File.ReadAllBytesAsync(file, cancellationToken);
        await Assert.That(bytes.AsSpan().StartsWith("SQLite format 3\0"u8)).IsTrue();
    }
}
