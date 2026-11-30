// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Properties for credential identity and rendering.</summary>
public partial class LoginInfoTests
{
    /// <summary>Credentials compare ordinally, and only the username is rendered.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task CredentialEqualityShouldBeOrdinal() =>
        Gen.Select(Gen.String.AlphaNumeric, Gen.String.AlphaNumeric).SampleAsync(async static parts =>
        {
            var user = $"i{parts.Item1}";
            var password = $"password:{parts.Item2}";
            var login = new LoginInfo(user, password);
            var equal = new LoginInfo(user, password);
            var distinct = new LoginInfo($"İ{parts.Item1}", password);

            await Assert.That(login.Equals((object)equal) && equal.Equals(login)).IsTrue();
            await Assert.That(login.GetHashCode()).IsEqualTo(equal.GetHashCode());
            await Assert.That(login.ToString().Contains(password, StringComparison.Ordinal)).IsFalse();
            await Assert.That(login.Equals(distinct) || login.Equals(null)).IsFalse();
        });
}
