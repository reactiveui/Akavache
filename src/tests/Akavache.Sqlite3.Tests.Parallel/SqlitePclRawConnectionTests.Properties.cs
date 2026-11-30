// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Property-based tests for the <see cref="SqlitePclRawConnection"/> encoding paths driven by CsCheck.</summary>
public partial class SqlitePclRawConnectionTests
{
    /// <summary>Largest number of keys or entries generated.</summary>
    private const int MaxEntries = 8;

    /// <summary>Largest generated payload in bytes.</summary>
    private const int MaxPayload = 4096;

    /// <summary>Largest number of text pieces in a generated key.</summary>
    private const int MaxKeyPieces = 6;

    /// <summary>Latest tick count used for generated timestamps, leaving room for offset conversion.</summary>
    private const long MaxTicks = 3_000_000_000_000_000_000L;

    /// <summary>Number of type names a generated entry can carry, where zero means no type.</summary>
    private const int TypeCount = 3;

    /// <summary>Expiry mode: no expiry.</summary>
    private const int ExpiryNone = 0;

    /// <summary>Expiry mode: one tick before now.</summary>
    private const int ExpiryJustBefore = 1;

    /// <summary>Expiry mode: exactly now.</summary>
    private const int ExpiryAtNow = 2;

    /// <summary>Expiry mode: one tick after now.</summary>
    private const int ExpiryJustAfter = 3;

    /// <summary>Expiry mode: a random instant.</summary>
    private const int ExpiryRandom = 4;

    /// <summary>Iterations for properties that write to a database per iteration.</summary>
    private const int DatabaseIterations = 40;

    /// <summary>Upper end of the control-character range that JSON must escape.</summary>
    private const char LastControlChar = '\u001f';

    /// <summary>Number of characters taken by the surrounding quotes.</summary>
    private const int QuotePairLength = 2;

    /// <summary>Code point of the JSON-hostile line separator.</summary>
    private const int LineSeparator = 0x2028;

    /// <summary>Code point of the JSON-hostile paragraph separator.</summary>
    private const int ParagraphSeparator = 0x2029;

    /// <summary>First astral code point sampled.</summary>
    private const int EmojiStart = 0x1F300;

    /// <summary>Last astral code point sampled.</summary>
    private const int EmojiEnd = 0x1F64F;

    /// <summary>First code point above ASCII sampled.</summary>
    private const int FirstNonAscii = 0xA0;

    /// <summary>Last basic-plane code point sampled, below the surrogate range.</summary>
    private const int LastBmpSample = 0x2FFF;

    /// <summary>Generator for keys full of JSON-sensitive text: quotes, backslashes, controls, line separators and astral characters.</summary>
    private static readonly Gen<string> HostileKey = Gen.OneOf(
            Gen.Char['\0', '\u007f'].Select(static c => c.ToString()),
            Gen.Const("\""),
            Gen.Const("\\"),
            Gen.Int[LineSeparator, ParagraphSeparator].Select(char.ConvertFromUtf32),
            Gen.Int[EmojiStart, EmojiEnd].Select(char.ConvertFromUtf32),
            Gen.Int[FirstNonAscii, LastBmpSample].Select(char.ConvertFromUtf32))
        .List[0, MaxKeyPieces]
        .Select(string.Concat);

    /// <summary>The key list serializes to a JSON array that parses back to exactly the same strings.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task SerializeKeysAsJsonShouldRoundTripThroughAJsonParser() =>
        HostileKey.List[0, MaxEntries]
            .SampleAsync(async static keys =>
            {
                using var document = JsonDocument.Parse(SqlitePclRawConnection.SerializeKeysAsJson(keys));
                var parsed = document.RootElement.EnumerateArray().Select(static element => element.GetString()).ToList();

                await Assert.That(parsed.SequenceEqual(keys)).IsTrue();
            });

    /// <summary>The escaper output is a quoted string with no raw control characters and no unescaped quote or backslash inside.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task AppendJsonStringShouldEscapeEverythingJsonRequires() =>
        HostileKey
            .SampleAsync(async static value =>
            {
                var builder = new StringBuilder();
                SqlitePclRawConnection.AppendJsonString(builder, value);
                var output = builder.ToString();

                await Assert.That(output[0]).IsEqualTo('"');
                await Assert.That(output[^1]).IsEqualTo('"');

                var inner = output.Substring(1, output.Length - QuotePairLength);
                for (var i = 0; i < inner.Length; i++)
                {
                    await Assert.That(inner[i] > LastControlChar).IsTrue();
                    if (inner[i] == '\\')
                    {
                        i++;
                        await Assert.That("\"\\bfnrtu".Contains(inner[i], StringComparison.Ordinal)).IsTrue();
                    }
                    else
                    {
                        await Assert.That(inner[i]).IsNotEqualTo('"');
                    }
                }
            });

    /// <summary>Upsert then every read path agrees with a model that hides expired rows and applies the type filter.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ReadsShouldAgreeWithAModelAfterUpsert()
    {
        using (Utility.WithEmptyDirectory(out var path))
        {
            var conn = SqlitePclRawConnection.Create(Path.Combine(path, "model.db"), password: null, readOnly: false);
            try
            {
                _ = await RecordingObserver<RxVoid>.RunAsync(conn.CreateSchema());
                var entryGen = Gen.Select(
                    HostileKey,
                    Gen.Int[0, TypeCount - 1],
                    Gen.Byte.Array[0, MaxPayload],
                    Gen.Long[0, MaxTicks],
                    Gen.Int[ExpiryNone, ExpiryRandom],
                    Gen.Long[0, MaxTicks])
                    .Select(static tuple => new EntrySpec(tuple.Item1, tuple.Item2, tuple.Item3, tuple.Item4, tuple.Item5, tuple.Item6));

                await Gen.Select(entryGen.List[0, MaxEntries], Gen.Long[1, MaxTicks], Gen.Int[0, TypeCount - 1])
                    .SampleAsync(
                        tuple => AssertModelAsync(conn, tuple.Item1, tuple.Item2, tuple.Item3),
                        iter: DatabaseIterations,
                        threads: 1);
            }
            finally
            {
                conn.Dispose();
            }
        }
    }

    /// <summary>Builds entries from generated tuples, keeping the first entry for each key.</summary>
    /// <param name="specs">The generated tuples.</param>
    /// <param name="nowTicks">The reference time in ticks.</param>
    /// <returns>The entries to store.</returns>
    private static List<CacheEntry> BuildEntries(List<EntrySpec> specs, long nowTicks)
    {
        var entries = new List<CacheEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, typeIndex, value, createdTicks, expiryMode, randomTicks) in specs)
        {
            if (!seen.Add(key))
            {
                continue;
            }

            DateTimeOffset? expiry = expiryMode switch
            {
                ExpiryNone => null,
                ExpiryJustBefore => new DateTimeOffset(nowTicks - 1, TimeSpan.Zero),
                ExpiryAtNow => new DateTimeOffset(nowTicks, TimeSpan.Zero),
                ExpiryJustAfter => new DateTimeOffset(nowTicks + 1, TimeSpan.Zero),
                _ => new DateTimeOffset(randomTicks, TimeSpan.Zero),
            };

            entries.Add(new(key, TypeNameOf(typeIndex), value, new DateTimeOffset(createdTicks, TimeSpan.Zero), expiry));
        }

        return entries;
    }

    /// <summary>Maps a generated type index to a type name, where zero is no type.</summary>
    /// <param name="typeIndex">The type index.</param>
    /// <returns>The type name, or <see langword="null"/>.</returns>
    private static string? TypeNameOf(int typeIndex) => typeIndex == 0 ? null : $"Type{typeIndex}";

    /// <summary>Compares two entries field by field, treating an empty payload as distinct from a missing one.</summary>
    /// <param name="expected">The expected entry.</param>
    /// <param name="actual">The entry read back.</param>
    /// <returns>Whether they match.</returns>
    private static bool SameEntry(CacheEntry expected, CacheEntry? actual) =>
        actual is not null
        && expected.Id == actual.Id
        && expected.TypeName == actual.TypeName
        && expected.CreatedAt.Equals(actual.CreatedAt)
        && Nullable.Equals(expected.ExpiresAt, actual.ExpiresAt)
        && actual.Value is not null
        && expected.Value!.AsSpan().SequenceEqual(actual.Value);

    /// <summary>Stores the specs, then checks Get, GetMany, GetAll, GetAllKeys and VacuumExpired against the model.</summary>
    /// <param name="conn">The connection.</param>
    /// <param name="specs">The generated entry tuples.</param>
    /// <param name="nowTicks">The reference time in ticks.</param>
    /// <param name="filterIndex">The type filter index, where zero means no filter.</param>
    /// <returns>A task.</returns>
    private static async Task AssertModelAsync(SqlitePclRawConnection conn, List<EntrySpec> specs, long nowTicks, int filterIndex)
    {
        _ = await RecordingObserver<RxVoid>.RunAsync(conn.InvalidateAll(null));
        var entries = BuildEntries(specs, nowTicks);
        var now = new DateTimeOffset(nowTicks, TimeSpan.Zero);
        var filter = TypeNameOf(filterIndex);
        _ = await RecordingObserver<RxVoid>.RunAsync(conn.Upsert(entries));

        var visible = entries.Where(entry => entry.ExpiresAt is null || entry.ExpiresAt.Value > now).ToList();
        var filtered = visible.Where(entry => filter is null || entry.TypeName == filter).ToList();

        foreach (var entry in entries)
        {
            var single = (await RecordingObserver<CacheEntry?>.CollectAsync(conn.Get(entry.Id!, filter, now))).FirstOrDefault();
            await Assert.That(filtered.Contains(entry) ? SameEntry(entry, single) : single is null).IsTrue();
        }

        var many = await RecordingObserver<CacheEntry>.CollectAsync(conn.GetMany([.. entries.Select(static entry => entry.Id!)], filter, now));
        var all = await RecordingObserver<CacheEntry>.CollectAsync(conn.GetAll(filter, now));
        var keys = await RecordingObserver<string>.CollectAsync(conn.GetAllKeys(filter, now));

        await Assert.That(many.Count).IsEqualTo(filtered.Count);
        await Assert.That(all.Count).IsEqualTo(filtered.Count);
        await Assert.That(keys.Count).IsEqualTo(filtered.Count);
        foreach (var entry in filtered)
        {
            await Assert.That(many.Exists(row => SameEntry(entry, row))).IsTrue();
            await Assert.That(all.Exists(row => SameEntry(entry, row))).IsTrue();
            await Assert.That(keys.Contains(entry.Id!)).IsTrue();
        }

        _ = await RecordingObserver<RxVoid>.RunAsync(conn.VacuumExpired(now));
        var afterVacuum = await RecordingObserver<string>.CollectAsync(conn.GetAllKeys(null, now));
        await Assert.That(afterVacuum.Count).IsEqualTo(visible.Count);
        var beforeCutoff = now.AddTicks(-1);
        var retained = await RecordingObserver<string>.CollectAsync(conn.GetAllKeys(null, beforeCutoff));
        var expectedRetained = entries.Count(entry => entry.ExpiresAt is null || entry.ExpiresAt >= now);
        await Assert.That(retained.Count).IsEqualTo(expectedRetained);
    }

    /// <summary>One generated cache entry before its expiry is resolved against the reference time.</summary>
    /// <param name="Key">The cache key.</param>
    /// <param name="TypeIndex">The type index, where zero is no type.</param>
    /// <param name="Value">The payload.</param>
    /// <param name="CreatedTicks">The creation time in ticks.</param>
    /// <param name="ExpiryMode">How the expiry relates to the reference time.</param>
    /// <param name="RandomTicks">The expiry ticks used by the random mode.</param>
    private readonly record struct EntrySpec(string Key, int TypeIndex, byte[] Value, long CreatedTicks, int ExpiryMode, long RandomTicks);
}
