// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for storing and erasing credentials by host.</summary>
public class LoginExtensionsTests
{
    /// <summary>Credential text round-trips, and erasing a host does not erase another host.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task LoginShouldRoundTripAndStayIsolatedByHost() =>
        Gen.Select(Gen.String.AlphaNumeric, Gen.String.AlphaNumeric, Gen.Int).SampleAsync(async static parts =>
        {
            var (user, secret, index) = parts;
            var firstHost = $"first-{index}";
            var secondHost = $"second-{index}";
            var unicodeUser = $"資料{user}";
            var password = $"🔑{secret}";
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.SaveLogin(unicodeUser, password, firstHost))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.SaveLogin(user, secret, secondHost))).IsNull();

            var first = (await RecordingObserver<LoginInfo>.CollectAsync(cache.GetLogin(firstHost))).Single();
            await Assert.That(first).IsEqualTo(new(unicodeUser, password));
            await Assert.That(first.ToString().Contains(password, StringComparison.Ordinal)).IsFalse();

            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(cache.EraseLogin(firstHost))).IsNull();
            await Assert.That(await RecordingObserver<LoginInfo>.RunAsync(cache.GetLogin(firstHost))).IsTypeOf<KeyNotFoundException>();
            var second = (await RecordingObserver<LoginInfo>.CollectAsync(cache.GetLogin(secondHost))).Single();
            await Assert.That(second).IsEqualTo(new(user, secret));
        });
}
