// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>Tests for login extension methods.</summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[Category("Akavache")]
public class LoginExtensionsTests
{
    /// <summary>File name of the encrypted database each login test creates in its own temporary directory.</summary>
    private const string LoginDatabaseFileName = "login_test.db";

    /// <summary>Grace period that lets the SQLite file handle close before the same file is reopened.</summary>
    private const int CacheCleanupDelayMilliseconds = 100;

    /// <summary>A placeholder credential used only by this test class.</summary>
    private static readonly string PlaceholderPassword = Utility.CreateRandomSecret();

    /// <summary>Password used to open the encrypted login database.</summary>
    private static readonly string DatabasePassword = Utility.CreateRandomSecret();

    /// <summary>Tests that SaveLogin and GetLogin work correctly with default host.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task SaveLoginAndGetLoginShouldWorkWithDefaultHost()
    {
        // Arrange
        SystemJsonSerializer serializer = new();
        using (Utility.WithEmptyDirectory(out var path))
        {
            EncryptedSqliteBlobCache cache = new(Path.Combine(path, LoginDatabaseFileName), DatabasePassword, serializer);
            const string accountName = "testuser";
            var password = Utility.CreateRandomSecret();

            try
            {
                // Act - Save login
                cache.SaveLogin(accountName, password).WaitForCompletion();

                // Act - Get login
                var loginInfo = cache.GetLogin().WaitForValue();

                // Assert
                using (Assert.Multiple())
                {
                    await Assert.That(loginInfo).IsNotNull();
                    await Assert.That(loginInfo.UserName).IsEqualTo(accountName);
                    await Assert.That(loginInfo.Password).IsEqualTo(password);
                }
            }
            finally
            {
                cache.Dispose();
            }
        }
    }

    /// <summary>Tests that SaveLogin and GetLogin work correctly with custom host.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task SaveLoginAndGetLoginShouldWorkWithCustomHost()
    {
        // Arrange
        SystemJsonSerializer serializer = new();
        using (Utility.WithEmptyDirectory(out var path))
        {
            EncryptedSqliteBlobCache cache = new(Path.Combine(path, LoginDatabaseFileName), DatabasePassword, serializer);
            const string accountName = "customuser";
            var password = Utility.CreateRandomSecret();
            const string host = "example.com";

            try
            {
                // Act - Save login with custom host
                cache.SaveLogin(accountName, password, host).WaitForCompletion();

                // Act - Get login with custom host
                var loginInfo = cache.GetLogin(host).WaitForValue();

                // Assert
                using (Assert.Multiple())
                {
                    await Assert.That(loginInfo).IsNotNull();
                    await Assert.That(loginInfo.UserName).IsEqualTo(accountName);
                    await Assert.That(loginInfo.Password).IsEqualTo(password);
                }
            }
            finally
            {
                cache.Dispose();
            }
        }
    }

    /// <summary>Tests that SaveLogin with expiration works correctly.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task SaveLoginWithExpirationShouldWork()
    {
        // Use a single serializer instance to avoid issues
        SystemJsonSerializer serializer = new();

        using (Utility.WithEmptyDirectory(out var path))
        {
            EncryptedSqliteBlobCache cache = new(Path.Combine(path, LoginDatabaseFileName), DatabasePassword, serializer);
            const string accountName = "expiringuser";
            var password = Utility.CreateRandomSecret();
            const string host = "expiring.example.com";
            var expiration = TimeProvider.System.GetLocalNow().AddHours(1);

            try
            {
                // Act - Save login with expiration
                cache.SaveLogin(accountName, password, host, expiration).WaitForCompletion();

                // Act - Get login before expiration
                var loginInfo = cache.GetLogin(host).WaitForValue();

                // Assert
                await Assert.That(loginInfo).IsNotNull();
                using (Assert.Multiple())
                {
                    await Assert.That(loginInfo.UserName).IsEqualTo(accountName);
                    await Assert.That(loginInfo.Password).IsEqualTo(password);
                }

                // Verify the expiration was set (we can check creation time)
                var createdAt = cache.GetCreatedAt($"login:{host}").WaitForValue();
                await Assert.That(createdAt).IsNotNull();
                await Assert.That(createdAt!.Value).IsLessThanOrEqualTo(TimeProvider.System.GetLocalNow());
            }
            finally
            {
                cache.Dispose();
            }
        }
    }

    /// <summary>Tests that EraseLogin removes login correctly.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task EraseLoginShouldRemoveLoginCorrectly()
    {
        // Arrange
        SystemJsonSerializer serializer = new();
        using (Utility.WithEmptyDirectory(out var path))
        {
            EncryptedSqliteBlobCache cache = new(Path.Combine(path, LoginDatabaseFileName), DatabasePassword, serializer);
            const string accountName = "erasableuser";
            var password = Utility.CreateRandomSecret();
            const string host = "erasable.example.com";

            try
            {
                // Act - Save login
                cache.SaveLogin(accountName, password, host).WaitForCompletion();

                // Verify login exists
                var loginInfo = cache.GetLogin(host).WaitForValue();
                await Assert.That(loginInfo).IsNotNull();
                await Assert.That(loginInfo.UserName).IsEqualTo(accountName);

                // Act - Erase login
                cache.EraseLogin(host).WaitForCompletion();

                // Assert - Login should no longer exist
                var getError = cache.GetLogin(host).WaitForError();
                await Assert.That(getError).IsTypeOf<KeyNotFoundException>();
            }
            finally
            {
                cache.Dispose();
            }
        }
    }

    /// <summary>
    /// Tests that GetLogin throws <see cref="KeyNotFoundException"/> when the stored
    /// entry deserializes to a null <see cref="LoginInfo"/>. This specifically
    /// exercises the null branch of the <c>x ?? throw</c> coalesce operator inside
    /// <c>LoginExtensions.GetLogin()</c> — the upstream cache miss path throws
    /// before reaching the Select, leaving that branch uncovered otherwise.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task GetLoginShouldThrowKeyNotFoundExceptionWhenStoredValueIsNull()
    {
        SystemJsonSerializer serializer = new();
        const string host = "null-login-host";
        const string key = $"login:{host}";

        using InMemoryBlobCache cache = new(ImmediateSequencer.Instance, serializer);

        // Writing an empty byte[] under the typed key causes GetObject<LoginInfo>
        // to emit a null value (it interprets empty payloads as stored nulls) so
        // the null branch of LoginExtensions.GetLogin's Select throw runs.
        cache.Insert(key, [], typeof(LoginInfo)).WaitForCompletion();

        var getError = cache.GetLogin(host).SubscribeGetError();
        await Assert.That(getError).IsTypeOf<KeyNotFoundException>();
    }

    /// <summary>
    /// Tests that the host-less <c>EraseLogin()</c> overload targets the default host: the entry
    /// saved under <see cref="LoginExtensions.DefaultHost"/> is removed while a login held against
    /// a named host is untouched.
    /// </summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task EraseLoginShouldEraseOnlyTheDefaultHostEntry()
    {
        SystemJsonSerializer serializer = new();
        const string namedHost = "named.example.com";
        const string namedUser = "nameduser";

        using InMemoryBlobCache cache = new(ImmediateSequencer.Instance, serializer);

        // Save against the default host explicitly, so erasing it can only succeed if the
        // host-less overload resolves to that same host.
        cache.SaveLogin("defaultuser", PlaceholderPassword, LoginExtensions.DefaultHost).WaitForCompletion();
        cache.SaveLogin(namedUser, PlaceholderPassword, namedHost).WaitForCompletion();

        cache.EraseLogin().WaitForCompletion();

        var defaultError = cache.GetLogin(LoginExtensions.DefaultHost).SubscribeGetError();
        await Assert.That(defaultError).IsTypeOf<KeyNotFoundException>();

        var namedLogin = cache.GetLogin(namedHost).SubscribeGetValue();
        await Assert.That(namedLogin).IsNotNull();
        await Assert.That(namedLogin!.UserName).IsEqualTo(namedUser);
    }

    /// <summary>Tests that GetLogin throws KeyNotFoundException when no login exists.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task GetLoginShouldThrowKeyNotFoundExceptionWhenNoLoginExists()
    {
        // Arrange
        SystemJsonSerializer serializer = new();
        using (Utility.WithEmptyDirectory(out var path))
        {
            EncryptedSqliteBlobCache cache = new(Path.Combine(path, LoginDatabaseFileName), DatabasePassword, serializer);
            const string host = "nonexistent.example.com";

            try
            {
                // Act & Assert
                var getError = cache.GetLogin(host).WaitForError();
                await Assert.That(getError).IsTypeOf<KeyNotFoundException>();
            }
            finally
            {
                cache.Dispose();
            }
        }
    }

    /// <summary>Tests that multiple hosts can have different login credentials.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task MultipleHostsShouldHaveDifferentCredentials()
    {
        // Arrange
        SystemJsonSerializer serializer = new();
        using (Utility.WithEmptyDirectory(out var path))
        {
            EncryptedSqliteBlobCache cache = new(Path.Combine(path, LoginDatabaseFileName), DatabasePassword, serializer);

            const string host1 = "site1.example.com";
            const string user1 = "user1";
            const string pass1 = "password1";

            const string host2 = "site2.example.com";
            const string user2 = "user2";
            const string pass2 = "password2";

            try
            {
                // Act - Save different credentials for different hosts
                cache.SaveLogin(user1, pass1, host1).WaitForCompletion();
                cache.SaveLogin(user2, pass2, host2).WaitForCompletion();

                // Act - Get credentials for each host
                var login1 = cache.GetLogin(host1).WaitForValue();
                var login2 = cache.GetLogin(host2).WaitForValue();

                // Assert - Each host should have its own credentials
                await Assert.That(login1).IsNotNull();
                using (Assert.Multiple())
                {
                    await Assert.That(login1.UserName).IsEqualTo(user1);
                    await Assert.That(login1.Password).IsEqualTo(pass1);

                    await Assert.That(login2).IsNotNull();
                }

                using (Assert.Multiple())
                {
                    await Assert.That(login2.UserName).IsEqualTo(user2);
                    await Assert.That(login2.Password).IsEqualTo(pass2);
                }

                using (Assert.Multiple())
                {
                    // Verify they are different
                    await Assert.That(login2.UserName).IsNotEqualTo(login1.UserName);
                    await Assert.That(login2.Password).IsNotEqualTo(login1.Password);
                }
            }
            finally
            {
                cache.Dispose();
            }
        }
    }

    /// <summary>Tests that SaveLogin overwrites previous credentials for the same host.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task SaveLoginShouldOverwritePreviousCredentials()
    {
        // Arrange
        SystemJsonSerializer serializer = new();
        using (Utility.WithEmptyDirectory(out var path))
        {
            EncryptedSqliteBlobCache cache = new(Path.Combine(path, LoginDatabaseFileName), DatabasePassword, serializer);
            const string host = "overwrite.example.com";

            const string originalUser = "originaluser";
            const string originalPass = "originalpass";

            const string newUser = "newuser";
            const string newPass = "newpass";

            try
            {
                // Act - Save original credentials
                cache.SaveLogin(originalUser, originalPass, host).WaitForCompletion();

                // Verify original credentials
                var originalLogin = cache.GetLogin(host).WaitForValue();
                using (Assert.Multiple())
                {
                    await Assert.That(originalLogin!.UserName).IsEqualTo(originalUser);
                    await Assert.That(originalLogin!.Password).IsEqualTo(originalPass);
                }

                // Act - Overwrite with new credentials
                cache.SaveLogin(newUser, newPass, host).WaitForCompletion();

                // Assert - Should get new credentials, not original
                var newLogin = cache.GetLogin(host).WaitForValue();
                await Assert.That(newLogin).IsNotNull();
                using (Assert.Multiple())
                {
                    await Assert.That(newLogin.UserName).IsEqualTo(newUser);
                    await Assert.That(newLogin.Password).IsEqualTo(newPass);
                }

                using (Assert.Multiple())
                {
                    // Verify old credentials are gone
                    await Assert.That(newLogin.UserName).IsNotEqualTo(originalUser);
                    await Assert.That(newLogin.Password).IsNotEqualTo(originalPass);
                }
            }
            finally
            {
                cache.Dispose();
            }
        }
    }

    /// <summary>Tests that login credentials persist across cache instances.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task LoginCredentialsShouldPersistAcrossCacheInstances()
    {
        // Arrange
        SystemJsonSerializer serializer = new();
        using (Utility.WithEmptyDirectory(out var path))
        {
            var dbPath = Path.Combine(path, "persistent_login_test.db");
            const string accountName = "persistentuser";
            var password = Utility.CreateRandomSecret();
            const string host = "persistent.example.com";

            // Act - Save credentials in first cache instance
            {
                EncryptedSqliteBlobCache cache1 = new(dbPath, DatabasePassword, serializer);
                try
                {
                    cache1.SaveLogin(accountName, password, host).WaitForCompletion();
                    cache1.Flush().WaitForCompletion();
                }
                finally
                {
                    cache1.Dispose();
                    await Task.Delay(CacheCleanupDelayMilliseconds); // Allow cleanup
                }
            }

            // Act - Retrieve credentials in second cache instance
            {
                EncryptedSqliteBlobCache cache2 = new(dbPath, DatabasePassword, serializer);
                try
                {
                    var loginInfo = cache2.GetLogin(host).WaitForValue();

                    // Assert
                    await Assert.That(loginInfo).IsNotNull();
                    using (Assert.Multiple())
                    {
                        await Assert.That(loginInfo.UserName).IsEqualTo(accountName);
                        await Assert.That(loginInfo.Password).IsEqualTo(password);
                    }
                }
                finally
                {
                    cache2.Dispose();
                }
            }
        }
    }

    /// <summary>Tests that login methods handle null and empty values appropriately.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task LoginMethodsShouldHandleEdgeCases()
    {
        // Arrange
        SystemJsonSerializer serializer = new();
        using (Utility.WithEmptyDirectory(out var path))
        {
            EncryptedSqliteBlobCache cache = new(Path.Combine(path, LoginDatabaseFileName), DatabasePassword, serializer);

            try
            {
                // Test with empty strings (should be allowed)
                cache.SaveLogin(string.Empty, string.Empty, "empty.example.com").WaitForCompletion();
                var emptyLogin = cache.GetLogin("empty.example.com").WaitForValue();
                await Assert.That(emptyLogin).IsNotNull();
                using (Assert.Multiple())
                {
                    await Assert.That(emptyLogin!.UserName).IsEqualTo(string.Empty);
                    await Assert.That(emptyLogin.Password).IsEqualTo(string.Empty);
                }

                // Test with whitespace
                cache.SaveLogin("  ", "  ", "whitespace.example.com").WaitForCompletion();
                var whitespaceLogin = cache.GetLogin("whitespace.example.com").WaitForValue();
                await Assert.That(whitespaceLogin).IsNotNull();
                using (Assert.Multiple())
                {
                    await Assert.That(whitespaceLogin!.UserName).IsEqualTo("  ");
                    await Assert.That(whitespaceLogin.Password).IsEqualTo("  ");
                }

                // Test with special characters
                const string specialUser = "user@domain.com";
                const string specialPass = "p@ssw0rd!#$%";
                cache.SaveLogin(specialUser, specialPass, "special.example.com").WaitForCompletion();
                var specialLogin = cache.GetLogin("special.example.com").WaitForValue();
                await Assert.That(specialLogin).IsNotNull();
                using (Assert.Multiple())
                {
                    await Assert.That(specialLogin!.UserName).IsEqualTo(specialUser);
                    await Assert.That(specialLogin.Password).IsEqualTo(specialPass);
                }
            }
            finally
            {
                cache.Dispose();
            }
        }
    }

    /// <summary>Tests that EraseLogin is idempotent (can be called multiple times safely).</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task EraseLoginShouldBeIdempotent()
    {
        // Arrange
        SystemJsonSerializer serializer = new();
        using (Utility.WithEmptyDirectory(out var path))
        {
            EncryptedSqliteBlobCache cache = new(Path.Combine(path, LoginDatabaseFileName), DatabasePassword, serializer);
            const string host = "idempotent.example.com";

            try
            {
                // Save a login first
                cache.SaveLogin("testuser", PlaceholderPassword, host).WaitForCompletion();

                // Erase it once
                cache.EraseLogin(host).WaitForCompletion();

                // Erase it again - should not throw
                cache.EraseLogin(host).WaitForCompletion();

                // Erase a non-existent login - should not throw
                cache.EraseLogin("nonexistent.example.com").WaitForCompletion();

                // Verify the login is still gone
                var getError = cache.GetLogin(host).WaitForError();
                await Assert.That(getError).IsTypeOf<KeyNotFoundException>();
            }
            finally
            {
                cache.Dispose();
            }
        }
    }
}
