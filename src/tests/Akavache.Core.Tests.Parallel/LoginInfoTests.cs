// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Tests for LoginInfo.</summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[Category("Akavache")]
public partial class LoginInfoTests
{
    /// <summary>The user name shared by the equality and rendering tests.</summary>
    private const string SampleUserName = "alice";

    /// <summary>The password paired with <see cref="SampleUserName"/>.</summary>
    private static readonly string SamplePassword = Utility.CreateRandomSecret();

    /// <summary>A password that differs from <see cref="SamplePassword"/>.</summary>
    private static readonly string OtherPassword = Utility.CreateRandomSecret();

    /// <summary>The password used by the constructor tests.</summary>
    private static readonly string FirstPassword = Utility.CreateRandomSecret();

    /// <summary>Tests the constructor with username and password sets the properties.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ConstructorShouldSetProperties()
    {
        LoginInfo login = new("user1", FirstPassword);
        await Assert.That(login.UserName).IsEqualTo("user1");
        await Assert.That(login.Password).IsEqualTo(FirstPassword);
    }

    /// <summary>Tests the internal constructor that takes a tuple.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task TupleConstructorShouldSetProperties()
    {
        LoginInfo login = new(("user2", "pass2"));
        await Assert.That(login.UserName).IsEqualTo("user2");
        await Assert.That(login.Password).IsEqualTo("pass2");
    }

    /// <summary>Tests <see cref="LoginInfo.ToString"/> renders the username.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ToStringShouldRenderUserName()
    {
        LoginInfo login = new(SampleUserName, SamplePassword);
        await Assert.That(login.ToString()).IsEqualTo($"UserName: {SampleUserName}");
    }

    /// <summary>Tests that <see cref="LoginInfo.Equals(object)"/> returns <see langword="false"/> for a non-<see cref="LoginInfo"/> argument.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ObjectEqualsShouldReturnFalseForDifferentType()
    {
        LoginInfo login = new(SampleUserName, SamplePassword);
        await Assert.That(login.Equals((object)"not-a-login")).IsFalse();
    }

    /// <summary>Tests that <see cref="LoginInfo.Equals(object)"/> returns <see langword="true"/> for a matching instance.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task ObjectEqualsShouldReturnTrueForMatchingInstance()
    {
        LoginInfo a = new(SampleUserName, SamplePassword);
        LoginInfo b = new(SampleUserName, SamplePassword);
        await Assert.That(a.Equals((object)b)).IsTrue();
    }

    /// <summary>Tests that <see cref="LoginInfo.Equals(LoginInfo)"/> short-circuits on reference equality.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task EqualsShouldReturnTrueForSameReference()
    {
        LoginInfo login = new(SampleUserName, SamplePassword);
        await Assert.That(login.Equals(login)).IsTrue();
    }

    /// <summary>Tests that <see cref="LoginInfo.Equals(LoginInfo)"/> compares both username and password.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task EqualsShouldReturnFalseWhenUsernameDiffers()
    {
        LoginInfo a = new(SampleUserName, SamplePassword);
        LoginInfo b = new("bob", SamplePassword);
        await Assert.That(a.Equals(b)).IsFalse();
    }

    /// <summary>Tests that <see cref="LoginInfo.Equals(LoginInfo)"/> returns <see langword="false"/> when only the password differs.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task EqualsShouldReturnFalseWhenPasswordDiffers()
    {
        LoginInfo a = new(SampleUserName, SamplePassword);
        LoginInfo b = new(SampleUserName, OtherPassword);
        await Assert.That(a.Equals(b)).IsFalse();
    }

    /// <summary>Tests that <see cref="LoginInfo.GetHashCode"/> yields the same value for equivalent instances.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task GetHashCodeShouldMatchForEqualInstances()
    {
        LoginInfo a = new(SampleUserName, SamplePassword);
        LoginInfo b = new(SampleUserName, SamplePassword);
        await Assert.That(a.GetHashCode()).IsEqualTo(b.GetHashCode());
    }
}
