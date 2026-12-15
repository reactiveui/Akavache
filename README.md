<div align="center">

<a href="https://github.com/reactiveui/Akavache"><img src="https://raw.githubusercontent.com/reactiveui/styleguide/master/logo_akavache/logo.svg" alt="Akavache" width="128"></a>

# Akavache: An Asynchronous Key-Value Store for Native Applications

[![Build](https://img.shields.io/github/actions/workflow/status/reactiveui/Akavache/ci-build.yml?branch=main&label=build&logo=githubactions&logoColor=white)](https://github.com/reactiveui/Akavache/actions/workflows/ci-build.yml)
[![NuGet](https://img.shields.io/nuget/v/Akavache?label=nuget&logo=nuget&logoColor=white&color=004880)](https://www.nuget.org/packages/Akavache)
[![Downloads](https://img.shields.io/nuget/dt/Akavache?label=downloads&logo=nuget&logoColor=white&color=004880)](https://www.nuget.org/packages/Akavache)
[![Coverage](https://img.shields.io/codecov/c/github/reactiveui/Akavache?label=coverage&logo=codecov&logoColor=white)](https://codecov.io/gh/reactiveui/Akavache)
[![License](https://img.shields.io/github/license/reactiveui/Akavache?color=blue)](https://github.com/reactiveui/Akavache/blob/main/LICENSE)
[![Discussions](https://img.shields.io/badge/discussions-ask%20a%20question-8A2BE2?logo=github&logoColor=white)](https://github.com/reactiveui/Akavache/discussions)

</div>

Akavache is an *asynchronous*, *persistent* (i.e., writes to disk) key-value store created for writing desktop and mobile applications in C#, based on SQLite3. Akavache is great for both storing important data (i.e., user settings) as well as cached local data that expires.

Try the [order cache examples](src/examples/README.md) to store an order offline, reopen an encrypted database, refresh a delivery note and observe a saved preference.

## What's New in V12

Akavache V12 rewrites the SQLite backend for direct SQLitePCLRaw 3.x access, replacing the sqlite-net-pcl ORM layer entirely. The result is lower per-operation allocations, dedicated worker-thread serialization of all native handle access, and commit coalescing for concurrent writes.

- **SQLitePCLRaw direct access**: Prepared statements cached and reused, parameters bound positionally — no ORM overhead
- **SQLite3MultipleCiphers**: Encrypted databases use SQLite3MC instead of sqlcipher
- **Observable-first settings**: `SettingsBase` properties are `IObservable<T>` — no more `.Wait()` deadlocks
- **AOT-safe serialization**: `JsonTypeInfo<T>` overloads for System.Text.Json, trim-safe out of the box
- **System.Text.Json package split**: Pure JSON package no longer pulls in Newtonsoft.Json
- **Thread-safe disposal**: All cache types use lock-free `Interlocked` patterns for idempotent dispose

See the **[Migration Guide: V11 to V12](docs/migration-v11-to-v12.md)** for upgrade instructions.

## Quick Start

### 1. Install Packages

```xml
<PackageReference Include="Akavache.Sqlite3" Version="*" />
<PackageReference Include="Akavache.SystemTextJson" Version="*" />
```

### 2. Initialize Akavache

> **Note:** `WithAkavache`, `WithAkavacheCacheDatabase` and `Initialize` always requires an `ISerializer` defined as a generic type, such as `WithAkavache<SystemJsonSerializer>`. This ensures the cache instance is properly configured for serialization.

#### Static Initialization (Recommended for most apps)
```csharp
using Akavache.Core;
using Akavache.SystemTextJson;
using Akavache.Sqlite3;
using Splat.Builder;

// Initialize with the builder pattern
AppBuilder.CreateSplatBuilder()
    .WithAkavacheCacheDatabase<SystemJsonSerializer>(builder =>
        builder.WithSqliteProvider() // REQUIRED: Explicitly initialize SQLite provider
               .WithSqliteDefaults(),
            "MyApp");
```

> **Important:** Always call `WithSqliteProvider()` explicitly before `WithSqliteDefaults()`. While `WithSqliteDefaults()` will automatically call `WithSqliteProvider()` if not already initialized (for backward compatibility), this automatic behavior is **deprecated and may be removed in future versions**. Explicit provider initialization is the recommended pattern for forward compatibility with other DI containers.

Plain `Akavache.Sqlite3` defaults configure `UserAccount`, `LocalMachine`, and `InMemory`. They intentionally leave `Secure` unconfigured because ordinary SQLite does not encrypt data at rest. Configure a genuine `ISecureBlobCache` explicitly, or use the encrypted provider with a non-empty password:

```csharp
using Akavache.EncryptedSqlite3;

var cachePassword = LoadCachePasswordFromSecureStorage();

AppBuilder.CreateSplatBuilder()
    .WithAkavacheCacheDatabase<SystemJsonSerializer>(builder =>
        builder.WithEncryptedSqliteProvider()
               .WithSqliteDefaults(cachePassword),
            "MyApp");
```

> **Upgrading:** If an earlier version wrote sensitive values through plain `WithSqliteDefaults()`, treat `Secure.db`, its `-wal` and `-shm` sidecars, and backups as plaintext. The encrypted provider uses the same file names and cannot open a plaintext database, so move `UserAccount.db`, `LocalMachine.db` and `Secure.db` aside before you switch. Migrate only required values into an encrypted cache, remove the plaintext copies according to your platform's storage and backup policies, and rotate reusable passwords, tokens, and keys.

#### Dependency Injection Registration (for DI containers)

```csharp
using Akavache.Core;
using Akavache.SystemTextJson;
using Akavache.Sqlite3;
using Splat.Builder;

// Example: Register Akavache with Splat DI
AppBuilder.CreateSplatBuilder()
    .WithAkavache<SystemJsonSerializer>(
        "MyApp",
        builder => builder.WithSqliteProvider()    // REQUIRED: Explicit provider initialization
                          .WithSqliteDefaults(),
        (splat, instance) => splat.RegisterLazySingleton(() => instance));

// For in-memory cache (testing or lightweight scenarios):
AppBuilder.CreateSplatBuilder()
    .WithAkavache<SystemJsonSerializer>(
        "Akavache",
        builder => builder.WithInMemoryDefaults(),  // No provider needed for in-memory
        (splat, instance) => splat.RegisterLazySingleton(() => instance));
```

### 3. Use the Cache

#### Basic Operations

```csharp
// Store an object
var user = new User { Name = "John", Email = "john@example.com" };
await CacheDatabase.UserAccount.InsertObject("current_user", user);

// Retrieve an object
var cachedUser = await CacheDatabase.UserAccount.GetObject<User>("current_user");

// Store with expiration
await CacheDatabase.LocalMachine.InsertObject("temp_data", someData, DateTimeOffset.Now.AddHours(1));

// Get or fetch pattern
var data = await CacheDatabase.LocalMachine.GetOrFetchObject("api_data", 
    async () => await httpClient.GetFromJsonAsync<ApiResponse>("https://api.example.com/data"));
```

#### Cache Types

An Akavache builder can expose four types of caches:

- **UserAccount**: User settings and preferences that should persist and potentially sync
- **LocalMachine**: Cached data that can be safely deleted by the system
- **Secure**: Encrypted storage for sensitive data when an encrypted provider is configured
- **InMemory**: Temporary storage that doesn't persist between app sessions

```csharp
// User preferences (persistent)
await CacheDatabase.UserAccount.InsertObject("user_settings", settings);

// API cache (temporary)
await CacheDatabase.LocalMachine.InsertObject("api_cache", apiData, DateTimeOffset.Now.AddHours(6));

// Sensitive data (encrypted by the configured secure provider)
await CacheDatabase.Secure.SaveLogin("john.doe", "secretPassword", "myapp.com");

// Session data (in-memory only)
await CacheDatabase.InMemory.InsertObject("current_session", sessionData);
```

## NuGet Packages

Install the packages that match your needs. At minimum you need the core package plus a storage backend and a serializer.

| Purpose | Package | NuGet |
| ------- | ------- | ----- |
| Core (in-memory cache) | [Akavache][AkavacheDoc] | [![AkavacheBadge]][AkavacheNuGet] |
| SQLite persistence | [Akavache.Sqlite3][Sqlite3Doc] | [![Sqlite3Badge]][Sqlite3NuGet] |
| Encrypted SQLite persistence | [Akavache.EncryptedSqlite3][EncryptedDoc] | [![EncryptedBadge]][EncryptedNuGet] |
| System.Text.Json serializer (recommended) | [Akavache.SystemTextJson][STJDoc] | [![STJBadge]][STJNuGet] |
| System.Text.Json BSON serializer | [Akavache.SystemTextJson.Bson][STJBsonDoc] | [![STJBsonBadge]][STJBsonNuGet] |
| Newtonsoft.Json serializer | [Akavache.NewtonsoftJson][NewtonsoftDoc] | [![NewtonsoftBadge]][NewtonsoftNuGet] |
| HTTP download and caching extensions | [Akavache.HttpDownloader][HttpDoc] | [![HttpBadge]][HttpNuGet] |
| Image/bitmap caching | [Akavache.Drawing][DrawingDoc] | [![DrawingBadge]][DrawingNuGet] |
| Application settings helpers | [Akavache.Settings][SettingsDoc] | [![SettingsBadge]][SettingsNuGet] |

[AkavacheNuGet]: https://www.nuget.org/packages/Akavache/
[AkavacheBadge]: https://img.shields.io/nuget/v/Akavache.svg
[AkavacheDoc]: https://github.com/reactiveui/Akavache

[Sqlite3NuGet]: https://www.nuget.org/packages/Akavache.Sqlite3/
[Sqlite3Badge]: https://img.shields.io/nuget/v/Akavache.Sqlite3.svg
[Sqlite3Doc]: https://github.com/reactiveui/Akavache

[EncryptedNuGet]: https://www.nuget.org/packages/Akavache.EncryptedSqlite3/
[EncryptedBadge]: https://img.shields.io/nuget/v/Akavache.EncryptedSqlite3.svg
[EncryptedDoc]: https://github.com/reactiveui/Akavache

[STJNuGet]: https://www.nuget.org/packages/Akavache.SystemTextJson/
[STJBadge]: https://img.shields.io/nuget/v/Akavache.SystemTextJson.svg
[STJDoc]: https://github.com/reactiveui/Akavache

[STJBsonNuGet]: https://www.nuget.org/packages/Akavache.SystemTextJson.Bson/
[STJBsonBadge]: https://img.shields.io/nuget/v/Akavache.SystemTextJson.Bson.svg
[STJBsonDoc]: https://github.com/reactiveui/Akavache

[NewtonsoftNuGet]: https://www.nuget.org/packages/Akavache.NewtonsoftJson/
[NewtonsoftBadge]: https://img.shields.io/nuget/v/Akavache.NewtonsoftJson.svg
[NewtonsoftDoc]: https://github.com/reactiveui/Akavache

[HttpNuGet]: https://www.nuget.org/packages/Akavache.HttpDownloader/
[HttpBadge]: https://img.shields.io/nuget/v/Akavache.HttpDownloader.svg
[HttpDoc]: https://github.com/reactiveui/Akavache

[DrawingNuGet]: https://www.nuget.org/packages/Akavache.Drawing/
[DrawingBadge]: https://img.shields.io/nuget/v/Akavache.Drawing.svg
[DrawingDoc]: https://github.com/reactiveui/Akavache

[SettingsNuGet]: https://www.nuget.org/packages/Akavache.Settings/
[SettingsBadge]: https://img.shields.io/nuget/v/Akavache.Settings.svg
[SettingsDoc]: https://github.com/reactiveui/Akavache

## Installation

Akavache uses a modular package structure. Choose the packages that match your needs:

### Core Package (In Memory only)
```xml
<PackageReference Include="Akavache" Version="*" />
```

### Storage Backends (Choose One - Recommended)
```xml
<!-- SQLite persistence (most common) -->
<PackageReference Include="Akavache.Sqlite3" Version="*" />

<!-- Encrypted SQLite persistence -->
<PackageReference Include="Akavache.EncryptedSqlite3" Version="*" />
```

### Serializers (Choose One - Required)
```xml
<!-- System.Text.Json (fastest, .NET native) -->
<PackageReference Include="Akavache.SystemTextJson" Version="*" />

<!-- Newtonsoft.Json (most compatible) -->
<PackageReference Include="Akavache.NewtonsoftJson" Version="*" />
```

### Optional Extensions
```xml
<!-- HTTP download and caching extensions -->
<PackageReference Include="Akavache.HttpDownloader" Version="*" />

<!-- Image/Bitmap support -->
<PackageReference Include="Akavache.Drawing" Version="*" />

<!-- Settings helpers -->
<PackageReference Include="Akavache.Settings" Version="*" />
```

## Framework Support

Akavache supports:

- ✅ **.NET Framework 4.7 to 4.8.1** - Windows desktop applications
- ✅ **.NET 10.0 and .NET 11.0** - Modern .NET applications
- ✅ **Mobile Targets** - `net10.0` and `net11.0` for `android`, `ios` and `maccatalyst`
- ✅ **Desktop Targets** - `net10.0-windows10.0.19041.0`, `net11.0-windows10.0.19041.0` (WinUI), `net10.0`, `net11.0` (cross-platform)

### Serializer Compatibility

| Serializer | .NET Framework 4.7+ | .NET 10.0+ | Mobile | Performance |
|------------|------------------------|-------------------|------------|--------|
| **System.Text.Json** | ✅ Via NuGet | ✅ | ✅ | **Fastest** |
| **Newtonsoft.Json** | ✅ Built-in | ✅ | ✅ | Compatible |

**Recommendation**: Use **System.Text.Json** for new projects for best performance. Use **Newtonsoft.Json** when migrating from older Akavache versions or when you need maximum compatibility.

## Akavache.Settings: Configuration Made Easy

Akavache.Settings provides a specialized settings database for application configuration that survives app updates and reinstalls.

### Quick Settings Example

```csharp
using Akavache.Settings;

// 1. Create a settings class — properties are IObservable<T>
public class AppSettings : SettingsBase
{
    public AppSettings() : base(nameof(AppSettings)) { }

    public IObservable<bool> EnableNotifications => GetOrCreateObservable(true);
    public IObservable<Unit> SetEnableNotifications(bool value) => SetObservable(value, nameof(EnableNotifications));

    public IObservable<string> UserName => GetOrCreateObservable("DefaultUser");
    public IObservable<Unit> SetUserName(string value) => SetObservable(value, nameof(UserName));
}

// 2. Initialize with your app
var appSettings = default(AppSettings);

AppBuilder.CreateSplatBuilder()
    .WithAkavache<SystemJsonSerializer>(builder =>
        builder.WithApplicationName("MyApp")
               .WithSqliteProvider()
               .WithSettingsStore<AppSettings>(settings => appSettings = settings));

// 3. Use the settings — subscribe for live updates or read once
await appSettings.SetUserName("John Doe");
await appSettings.SetEnableNotifications(false);

var name = await appSettings.UserName.FirstAsync();
Console.WriteLine($"User: {name}");
```

Settings are automatically persisted and will survive app updates, making them perfect for user preferences and application configuration.

## Documentation

📚 **Complete documentation is available in the [/docs](docs/) folder:**

- **[Installation Guide](docs/installation.md)** - Detailed installation and package selection
- **[Configuration](docs/configuration.md)** - Builder pattern, providers, and advanced setup
- **[Serializers](docs/serializers.md)** - System.Text.Json vs Newtonsoft.Json comparison
- **[Cache Types](docs/cache-types.md)** - UserAccount, LocalMachine, Secure, and InMemory caches
- **[Basic Operations](docs/basic-operations.md)** - CRUD operations and error handling
- **[Migration: V10 → V11](docs/migration-v10-to-v11.md)** - Upgrading from V10.x to V11.x
- **[Migration: V11 → V12](docs/migration-v11-to-v12.md)** - Upgrading from V11.x to V12.x
- **[Settings Management](docs/settings.md)** - Complete Akavache.Settings guide
- **[Platform Notes](docs/platform-notes.md)** - Platform-specific guidance
- **[Performance](docs/performance.md)** - Benchmarks and optimization tips
- **[Best Practices](docs/best-practices.md)** - Recommended patterns and anti-patterns
- **[Troubleshooting](docs/troubleshooting/)** - Common issues and solutions

## Contribute

Akavache is part of [ReactiveUI](https://github.com/reactiveui) and is released under the [MIT license](https://github.com/reactiveui/Akavache/blob/main/LICENSE). We welcome contributions of every size, from bug reports and documentation to features and tests.

- **Questions:** ask in [GitHub Discussions](https://github.com/reactiveui/Akavache/discussions).
- **Bugs and feature requests:** open a [GitHub issue](https://github.com/reactiveui/Akavache/issues/new/choose).
- **Larger changes:** open an issue or discussion first, so we can agree on the approach before you start.
- **Contributor guide:** read [reactiveui.net/contribute](https://www.reactiveui.net/contribute/) for [building and testing](https://www.reactiveui.net/contribute/building-and-testing/) and [pull requests](https://www.reactiveui.net/contribute/pull-requests/).

### Coding standards

Every pull request must meet these standards. The build checks most of them.

- Follow the [ReactiveUI C# style guide](https://www.reactiveui.net/contribute/software-style-guide/code-style/).
- The repository's `.editorconfig` and the StyleSharp, PerformanceSharp and SecuritySharp analyzers run on every build. Fix each finding in the code. Do not suppress it or relax the `.editorconfig`.
- Add tests for every bug fix and new feature.
- Document public APIs with XML documentation comments.
- Write commit messages in the [Conventional Commits](https://www.reactiveui.net/contribute/software-style-guide/commit-message-convention/) format.
- Follow the [Code of Conduct](https://github.com/reactiveui/.github/blob/main/CODE_OF_CONDUCT.md).

### Support the project

- Sponsor the maintainers on GitHub Sponsors: [reactivemarbles](https://github.com/sponsors/reactivemarbles), [glennawatson](https://github.com/sponsors/glennawatson) and [chrispulman](https://github.com/sponsors/chrispulman).
- Ask your employer to support open source, for example with the [balanced employee IP agreement](https://github.com/github/balanced-employee-ip-agreement).

## Sponsors

[JetBrains](https://www.jetbrains.com/) gives ReactiveUI's maintainers licences for its tools through its
[open source support programme](https://www.jetbrains.com/community/opensource/).
[Anthropic](https://www.anthropic.com/) supports them with [Claude](https://claude.com/) through
[Claude for Open Source](https://claude.com/contact-sales/claude-for-oss).
[OpenAI](https://openai.com/) supports them with [Codex](https://openai.com/codex/) through
[Codex for Open Source](https://developers.openai.com/community/codex-for-oss).
[Snyk](https://snyk.io/) gives the maintainers access to security tools through its
[Secure Developer Program](https://snyk.io/open-source/).

This project is tested with [BrowserStack](https://www.browserstack.com/).

[![JetBrains](https://raw.githubusercontent.com/reactiveui/website/main/docs/images/sponsors/jetbrains.svg)](https://www.jetbrains.com/)
[![Claude by Anthropic](https://raw.githubusercontent.com/reactiveui/website/main/docs/images/sponsors/claude.svg)](https://claude.com/)
[![OpenAI](https://raw.githubusercontent.com/reactiveui/website/main/docs/images/sponsors/openai.svg)](https://openai.com/codex/)
[![Sponsored by Snyk](https://raw.githubusercontent.com/reactiveui/website/e37a112f97ea2e9ea54b21bb7ed9e56df034d618/docs/images/sponsors/snyk.svg)](https://snyk.io/)

See [our sponsors](https://www.reactiveui.net/sponsors/) for more information.
JetBrains, Claude, Anthropic, OpenAI and Codex names and logos are trademarks of their respective owners.
Snyk and the Snyk logo are trademarks of Snyk Ltd.

## License

Akavache is licensed under the [MIT License](LICENSE).
