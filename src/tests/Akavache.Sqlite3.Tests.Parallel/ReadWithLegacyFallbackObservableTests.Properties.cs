// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Property-based tests for <see cref="ReadWithLegacyFallbackObservable"/> driven by CsCheck.</summary>
public partial class ReadWithLegacyFallbackObservableTests
{
    /// <summary>Store state: the key is absent from the V11 table.</summary>
    private const int V11Absent = 0;

    /// <summary>Store state: the V11 row holds a payload.</summary>
    private const int V11WithValue = 1;

    /// <summary>Store state: the V11 row exists with a null payload.</summary>
    private const int V11NullValue = 2;

    /// <summary>The fallback returns the V11 bytes when present, else the legacy bytes, else a not-found error that names the key and type.</summary>
    /// <returns>A task.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task FallbackShouldPreferV11ThenLegacyThenNotFound() =>
        Gen.Select(
                Gen.String.AlphaNumeric.Where(static value => value.Length > 0),
                Gen.Int[V11Absent, V11NullValue],
                Gen.Bool,
                Gen.Bool,
                Gen.Byte.Array[1, 8],
                Gen.Byte.Array[1, 8])
            .SampleAsync(async static tuple =>
            {
                var (key, v11State, legacyPresent, typed, v11Bytes, legacyBytes) = tuple;
                var typeName = typed ? typeof(string).FullName : null;
                using var connection = new InMemoryAkavacheConnection();

                if (v11State != V11Absent)
                {
                    var payload = v11State == V11WithValue ? v11Bytes : null;
                    _ = await RecordingObserver<RxVoid>.RunAsync(connection.Upsert([new CacheEntry(key, typeName, payload, TimeProvider.System.GetUtcNow(), null)]));
                }

                if (legacyPresent)
                {
                    connection.LegacyV10Store[key] = legacyBytes;
                }
                else if (v11State == V11WithValue)
                {
                    // A V11 hit must never reach the legacy store, so make any legacy query fail loudly.
                    connection.FailLegacyRead = true;
                }

                var observer = RecordingObserver<byte[]>.Attach(
                    new ReadWithLegacyFallbackObservable(connection, key, typed ? typeof(string) : null, TimeProvider.System));
                var error = await observer.Completion;

                await Assert.That(observer.TerminalCount).IsEqualTo(1);
                if (v11State == V11WithValue)
                {
                    await Assert.That(error).IsNull();
                    await Assert.That(observer.Items.Single().SequenceEqual(v11Bytes)).IsTrue();
                }
                else if (legacyPresent)
                {
                    await Assert.That(error).IsNull();
                    await Assert.That(observer.Items.Single().SequenceEqual(legacyBytes)).IsTrue();
                }
                else
                {
                    await Assert.That(observer.Items.Count).IsEqualTo(0);
                    await Assert.That(error).IsTypeOf<KeyNotFoundException>();
                    await Assert.That(error!.Message).Contains($"'{key}'");
                    await Assert.That(error.Message.Contains(typeof(string).FullName!, StringComparison.Ordinal)).IsEqualTo(typed);
                }
            });
}
