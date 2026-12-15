// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests;
#else
namespace Akavache.Tests;
#endif

/// <summary>
/// Tests for WithLegacyFileLocation builder method and FileLocationOption behavior.
/// Validates that V10→V11 migration scenarios work correctly when using legacy file locations.
/// </summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[Category("Akavache")]
public class LegacyFileLocationTests
{
    /// <summary>The cache slot whose legacy directory differs most visibly from the isolated-storage one.</summary>
    private const string UserAccountSlot = "UserAccount";

    /// <summary>Verifies that WithLegacyFileLocation sets the FileLocationOption to Legacy.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task WithLegacyFileLocation_SetsFileLocationOptionToLegacy()
    {
        // Arrange
        var builder = CacheDatabase.CreateBuilder(nameof(LegacyFileLocationTests));

        // Act
        _ = builder.WithLegacyFileLocation();

        // Assert
        await Assert.That(builder.FileLocationOption).IsEqualTo(FileLocationOption.Legacy);
    }

    /// <summary>Verifies that the default FileLocationOption is Default.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task CreateBuilder_DefaultFileLocationOption_IsDefault()
    {
        // Act
        var builder = CacheDatabase.CreateBuilder(nameof(LegacyFileLocationTests));

        // Assert
        await Assert.That(builder.FileLocationOption).IsEqualTo(FileLocationOption.Default);
    }

    /// <summary>Verifies that CreateBuilder with explicit Legacy option sets it correctly.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task CreateBuilder_WithLegacyOption_SetsFileLocationOptionToLegacy()
    {
        // Act
        var builder = CacheDatabase.CreateBuilder(nameof(LegacyFileLocationTests), FileLocationOption.Legacy);

        // Assert
        await Assert.That(builder.FileLocationOption).IsEqualTo(FileLocationOption.Legacy);
    }

    /// <summary>Verifies that callers of the retained parameterless overload get the default file location.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    /// <exception cref="MissingMethodException">The parameterless overload is missing.</exception>
    [Test]
    public async Task CreateBuilder_ObsoleteParameterlessOverload_UsesDefaultFileLocation()
    {
        // Bind the retained signature directly, as existing binaries do.
        var method = typeof(CacheDatabase).GetMethod(nameof(CacheDatabase.CreateBuilder), Type.EmptyTypes)
            ?? throw new MissingMethodException(nameof(CacheDatabase), nameof(CacheDatabase.CreateBuilder));
        var createBuilder = method.CreateDelegate<Func<IAkavacheBuilder>>();

        await Assert.That(createBuilder().FileLocationOption).IsEqualTo(FileLocationOption.Default);
    }

    /// <summary>Verifies that the retained overload honors an explicitly selected legacy file location.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    /// <exception cref="MissingMethodException">The file-location overload is missing.</exception>
    [Test]
    public async Task CreateBuilder_ObsoleteFileLocationOverload_UsesSelectedFileLocation()
    {
        var method = typeof(CacheDatabase).GetMethod(nameof(CacheDatabase.CreateBuilder), [typeof(FileLocationOption)])
            ?? throw new MissingMethodException(nameof(CacheDatabase), nameof(CacheDatabase.CreateBuilder));
        var createBuilder = method.CreateDelegate<Func<FileLocationOption, IAkavacheBuilder>>();

        await Assert.That(createBuilder(FileLocationOption.Legacy).FileLocationOption).IsEqualTo(FileLocationOption.Legacy);
    }

    /// <summary>Verifies that WithLegacyFileLocation returns the builder for fluent chaining.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task WithLegacyFileLocation_ReturnsSameBuilder_ForFluentChaining()
    {
        // Arrange
        var builder = CacheDatabase.CreateBuilder(nameof(LegacyFileLocationTests));

        // Act
        var result = builder.WithLegacyFileLocation();

        // Assert
        await Assert.That(result).IsSameReferenceAs(builder);
    }

    /// <summary>Verifies that WithLegacyFileLocation can be chained with other builder methods.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task WithLegacyFileLocation_CanBeChainedWithOtherMethods()
    {
        // Arrange & Act
        var builder = CacheDatabase.CreateBuilder("TestApp")
            .WithLegacyFileLocation()
            .WithSerializer<SystemJsonSerializer>();

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(builder.FileLocationOption).IsEqualTo(FileLocationOption.Legacy);
            await Assert.That(builder.ApplicationName).IsEqualTo("TestApp");
        }
    }

    /// <summary>Verifies that legacy file location produces different cache directories than the default.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task LegacyFileLocation_ProducesDifferentPath_ThanDefault()
    {
        // Arrange
        const string appName = "LegacyPathTest";

        var defaultBuilder = CacheDatabase.CreateBuilder(appName)
            .WithSerializer<SystemJsonSerializer>();

        var legacyBuilder = CacheDatabase.CreateBuilder(appName, FileLocationOption.Legacy)
            .WithSerializer<SystemJsonSerializer>();

        // Act
        var defaultPath = defaultBuilder.GetIsolatedCacheDirectory(UserAccountSlot);
        var legacyPath = legacyBuilder.GetLegacyCacheDirectory(UserAccountSlot);

        // Assert - the paths should be different (isolated storage vs legacy app data)
        await Assert.That(defaultPath).IsNotNull();
        await Assert.That(legacyPath).IsNotNull();
        await Assert.That(defaultPath).IsNotEqualTo(legacyPath);
    }

    /// <summary>Verifies that the legacy directory for UserAccount points to the expected location.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GetLegacyCacheDirectory_UserAccount_ContainsApplicationName()
    {
        // Arrange
        const string appName = "LegacyDirTest";
        var builder = CacheDatabase.CreateBuilder(appName, FileLocationOption.Legacy)
            .WithSerializer<SystemJsonSerializer>();

        // Act
        var legacyPath = builder.GetLegacyCacheDirectory(UserAccountSlot);

        // Assert
        await Assert.That(legacyPath).IsNotNull();
        await Assert.That(legacyPath!).Contains(appName);
    }

    /// <summary>Verifies that legacy Secure directory points to SecretCache subdirectory.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GetLegacyCacheDirectory_Secure_ContainsSecretCache()
    {
        // Arrange
        const string appName = "LegacySecureDirTest";
        var builder = CacheDatabase.CreateBuilder(appName, FileLocationOption.Legacy)
            .WithSerializer<SystemJsonSerializer>();

        // Act
        var legacyPath = builder.GetLegacyCacheDirectory("Secure");

        // Assert
        await Assert.That(legacyPath).IsNotNull();
        await Assert.That(legacyPath!).Contains("SecretCache");
    }

    /// <summary>Verifies that legacy LocalMachine directory points to BlobCache subdirectory.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task GetLegacyCacheDirectory_LocalMachine_ContainsBlobCache()
    {
        // Arrange
        const string appName = "LegacyLocalMachineDirTest";
        var builder = CacheDatabase.CreateBuilder(appName, FileLocationOption.Legacy)
            .WithSerializer<SystemJsonSerializer>();

        // Act
        var legacyPath = builder.GetLegacyCacheDirectory("LocalMachine");

        // Assert
        await Assert.That(legacyPath).IsNotNull();
        await Assert.That(legacyPath!).Contains("BlobCache");
    }

    /// <summary>Verifies that Initialize with FileLocationOption.Legacy creates caches at legacy paths.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task Initialize_WithLegacyFileLocation_CreatesCachesAtLegacyPaths()
    {
        // Arrange
        var testAppName = $"LegacyInitTest_{Guid.NewGuid():N}";
        Sqlite3.AkavacheBuilderExtensions.ResetSqliteProviderForTests();

        try
        {
            // Act
            CacheDatabase.Initialize<SystemJsonSerializer>(
                configure: static builder =>
                {
                    _ = builder.WithSqliteProvider();
                    _ = builder.WithSqliteDefaults();
                },
                applicationName: testAppName,
                fileLocationOption: FileLocationOption.Legacy);

            // Assert - non-secure defaults should be initialized
            using (Assert.Multiple())
            {
                await Assert.That(CacheDatabase.UserAccount).IsNotNull();
                await Assert.That(CacheDatabase.LocalMachine).IsNotNull();
                await Assert.That(CacheDatabase.CurrentInstance!.Secure).IsNull();
                await Assert.That(CacheDatabase.InMemory).IsNotNull();
            }
        }
        finally
        {
            await CacheDatabase.ResetForTests();
            Sqlite3.AkavacheBuilderExtensions.ResetSqliteProviderForTests();
        }
    }

    /// <summary>Verifies that WithLegacyFileLocation in builder chain initializes caches correctly.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task WithLegacyFileLocation_InBuilderChain_InitializesCachesCorrectly()
    {
        // Arrange
        var testAppName = $"LegacyBuilderChainTest_{Guid.NewGuid():N}";
        Sqlite3.AkavacheBuilderExtensions.ResetSqliteProviderForTests();

        try
        {
            // Act - using the new fluent builder method
            CacheDatabase.Initialize<SystemJsonSerializer>(
                configure: static builder =>
                {
                    _ = builder.WithLegacyFileLocation()
                           .WithSqliteProvider()
                           .WithSqliteDefaults();
                },
                applicationName: testAppName);

            // Assert - non-secure defaults should be initialized and functional
            using (Assert.Multiple())
            {
                await Assert.That(CacheDatabase.UserAccount).IsNotNull();
                await Assert.That(CacheDatabase.LocalMachine).IsNotNull();
                await Assert.That(CacheDatabase.CurrentInstance!.Secure).IsNull();
                await Assert.That(CacheDatabase.InMemory).IsNotNull();
            }
        }
        finally
        {
            await CacheDatabase.ResetForTests();
            Sqlite3.AkavacheBuilderExtensions.ResetSqliteProviderForTests();
        }
    }

    /// <summary>Verifies that data can be written and read with legacy file locations.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task LegacyFileLocation_CanWriteAndReadData()
    {
        // Arrange
        var testAppName = $"LegacyDataTest_{Guid.NewGuid():N}";
        Sqlite3.AkavacheBuilderExtensions.ResetSqliteProviderForTests();

        try
        {
            CacheDatabase.Initialize<SystemJsonSerializer>(
                configure: static builder =>
                {
                    _ = builder.WithLegacyFileLocation()
                           .WithSqliteProvider()
                           .WithSqliteDefaults();
                },
                applicationName: testAppName);

            // Act - write data
            const string testKey = "test-key";
            const string testValue = "test-value";
            await CacheDatabase.UserAccount.InsertObject(testKey, testValue);

            // Assert - read data back
            var result = await CacheDatabase.UserAccount.GetObject<string>(testKey);
            await Assert.That(result).IsEqualTo(testValue);
        }
        finally
        {
            await CacheDatabase.ResetForTests();
            Sqlite3.AkavacheBuilderExtensions.ResetSqliteProviderForTests();
        }
    }

    /// <summary>Verifies that SettingsCachePath uses legacy directory when legacy option is set.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task SettingsCachePath_WithLegacyOption_UsesLegacyDirectory()
    {
        // Arrange
        const string appName = "LegacySettingsPathTest";

        var defaultBuilder = CacheDatabase.CreateBuilder(appName)
            .WithSerializer<SystemJsonSerializer>();

        var legacyBuilder = CacheDatabase.CreateBuilder(appName, FileLocationOption.Legacy)
            .WithSerializer<SystemJsonSerializer>();

        // Act
        var defaultPath = defaultBuilder.SettingsCachePath;
        var legacyPath = legacyBuilder.SettingsCachePath;

        // Assert - paths should be different
        await Assert.That(defaultPath).IsNotNull();
        await Assert.That(legacyPath).IsNotNull();
        await Assert.That(defaultPath).IsNotEqualTo(legacyPath);
    }

    /// <summary>Verifies that data written with legacy location can be read back after re-initialization.</summary>
    /// <returns>A task representing the asynchronous test operation.</returns>
    [Test]
    public async Task LegacyFileLocation_DataPersistsAcrossReinitialization()
    {
        // Arrange
        var testAppName = $"LegacyPersistTest_{Guid.NewGuid():N}";
        const string testKey = "persist-key";
        const string testValue = "persist-value";
        Sqlite3.AkavacheBuilderExtensions.ResetSqliteProviderForTests();

        try
        {
            // Act - write data with first initialization
            CacheDatabase.Initialize<SystemJsonSerializer>(
                configure: static builder =>
                {
                    _ = builder.WithLegacyFileLocation()
                           .WithSqliteProvider()
                           .WithSqliteDefaults();
                },
                applicationName: testAppName);

            await CacheDatabase.UserAccount.InsertObject(testKey, testValue);
            await CacheDatabase.UserAccount.Flush();

            // Reinitialize
            await CacheDatabase.ResetForTests();
            Sqlite3.AkavacheBuilderExtensions.ResetSqliteProviderForTests();

            CacheDatabase.Initialize<SystemJsonSerializer>(
                configure: static builder =>
                {
                    _ = builder.WithLegacyFileLocation()
                           .WithSqliteProvider()
                           .WithSqliteDefaults();
                },
                applicationName: testAppName);

            // Assert - data should still be there
            var result = await CacheDatabase.UserAccount.GetObject<string>(testKey);
            await Assert.That(result).IsEqualTo(testValue);
        }
        finally
        {
            await CacheDatabase.ResetForTests();
            Sqlite3.AkavacheBuilderExtensions.ResetSqliteProviderForTests();
        }
    }
}
