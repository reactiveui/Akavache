# Platform-Specific Notes

This guide covers platform-specific configuration, requirements, and considerations for using Akavache across different target platforms.

## .NET MAUI

> **Note:** MAUI is supported on **.NET 10** and **.NET 11**. See the [MAUI app lifecycle documentation](https://learn.microsoft.com/en-us/dotnet/maui/fundamentals/app-lifecycle?view=net-maui-10.0) for official guidance.

### Supported Target Frameworks
- `net10.0-android`, `net11.0-android` - Android applications
- `net10.0-ios`, `net11.0-ios` - iOS applications
- `net10.0-maccatalyst`, `net11.0-maccatalyst` - Mac Catalyst applications
- `net10.0-windows10.0.19041.0`, `net11.0-windows10.0.19041.0` - Windows applications (WinUI)

### Configuration

```csharp
// In MauiProgram.cs
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        // Initialize Akavache early in the MAUI startup process
        AppBuilder.CreateSplatBuilder()
            .WithAkavacheCacheDatabase<SystemJsonSerializer>(cacheBuilder =>
                cacheBuilder.WithApplicationName("MyMauiApp")
                        .WithSqliteProvider()           // REQUIRED: Explicit provider
                        .WithSqliteDefaults());

        return builder.Build();
    }
}
```

### Example Project Configuration

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net10.0-android;net10.0-ios;net10.0-maccatalyst</TargetFrameworks>
    <TargetFrameworks Condition="$([MSBuild]::IsOSPlatform('windows'))">$(TargetFrameworks);net10.0-windows10.0.19041.0</TargetFrameworks>
    <UseMaui>true</UseMaui>
    <SingleProject>true</SingleProject>
    <MauiVersion>10.0.130</MauiVersion>
    <!-- Other MAUI configuration -->
  </PropertyGroup>
  
  <ItemGroup>
    <PackageReference Include="Microsoft.Maui.Controls" Version="10.0.130" />
    <PackageReference Include="Akavache.Sqlite3" Version="11.1.*" />
    <PackageReference Include="Akavache.SystemTextJson" Version="11.1.*" />
  </ItemGroup>
</Project>
```

### MAUI-Specific Considerations

- **Initialize early** in `MauiProgram.cs` before any UI components are created
- **Store `DateTimeOffset` or UTC `DateTime` values** to avoid timezone issues across platforms (see [DateTime Handling](#datetime-handling))
- **Consider platform differences** in file system access and caching policies
- **Test thoroughly** on all target platforms as behavior can vary

## WPF Applications

### Configuration

```csharp
// In App.xaml.cs
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        ConfigureAkavache();
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Important: Shutdown Akavache properly to ensure data integrity
        CacheDatabase.Shutdown().Wait();
        base.OnExit(e);
    }

    private static void ConfigureAkavache()
    {
        AppBuilder.CreateSplatBuilder()
            .WithAkavacheCacheDatabase<SystemJsonSerializer>(builder =>
                builder.WithApplicationName("MyWpfApp")
                   .WithSqliteProvider()            // REQUIRED: Explicit provider
                   .WithSqliteDefaults());
    }
}
```

### WPF-Specific Considerations

- **Proper shutdown** is crucial to prevent data corruption
- **Thread safety** - Akavache is thread-safe but consider UI thread marshaling
- **File system permissions** - Ensure app has write access to cache directories
- **Application lifecycle** - Handle suspension and resumption correctly

## iOS Specific

### Configuration

```csharp
// In AppDelegate.cs or SceneDelegate.cs
public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
{
    AppBuilder.CreateSplatBuilder()
        .WithAkavacheCacheDatabase<SystemJsonSerializer>(builder =>
            builder.WithApplicationName("MyiOSApp")
               .WithSqliteProvider()        // REQUIRED: Explicit provider
               .WithSqliteDefaults());

    return base.FinishedLaunching(application, launchOptions);
}
```

### iOS-Specific Considerations

#### File System and Backup
- **Cache location**: `Library/Caches/` (not backed up by iTunes/iCloud)
- **Backup considerations**: UserAccount cache may be backed up to iCloud
- **Storage limitations**: iOS may delete cache data when storage is low

#### Security and Keychain Integration

Akavache does not automatically store encryption keys in iOS Keychain. After adding `Akavache.EncryptedSqlite3`, load an application-managed password from Keychain, then pass that non-empty value to the encrypted provider:

```csharp
var cachePassword = LoadPasswordFromKeychain();

AppBuilder.CreateSplatBuilder()
    .WithAkavacheCacheDatabase<SystemJsonSerializer>(builder =>
        builder.WithApplicationName("MyiOSApp")
               .WithEncryptedSqliteProvider()
               .WithSqliteDefaults(cachePassword));

await CacheDatabase.Secure.InsertObject("sensitive_data", secretData);
```

#### Background and Foreground Transitions
```csharp
// In AppDelegate.cs
public override void DidEnterBackground(UIApplication application)
{
    // Flush any pending writes before backgrounding
    CacheDatabase.Flush().Wait();
}
```

#### Memory Management
- **Use InMemory cache sparingly** - iOS has aggressive memory management
- **Monitor memory warnings** and clear unnecessary cached data
- **Consider cache size limits** based on device capabilities

## Android Specific

### Configuration

```csharp
// In MainActivity.cs or Application class
protected override void OnCreate(Bundle savedInstanceState)
{
    base.OnCreate(savedInstanceState);

    AppBuilder.CreateSplatBuilder()
        .WithAkavacheCacheDatabase<SystemJsonSerializer>(builder =>
            builder.WithApplicationName("MyAndroidApp")
               .WithSqliteProvider()        // REQUIRED: Explicit provider
               .WithSqliteDefaults());
}
```

### Android-Specific Considerations

#### File System and Permissions
- **Cache location**: `{ApplicationData}/cache/` (internal storage)
- **External storage**: Requires additional permissions for external cache
- **Backup policies**: Respect Android's auto-backup configuration

#### Application Lifecycle
```csharp
// In MainActivity.cs
protected override void OnPause()
{
    // Ensure data is persisted before app is paused
    CacheDatabase.Flush().Wait();
    base.OnPause();
}
```

#### ProGuard/R8 Considerations
```xml
<!-- In proguard-rules.pro or rules.txt -->
-keep class Akavache.** { *; }
-keep class YourApp.Models.** { *; }
-dontwarn Akavache.**
```

#### Background Processing
- **Be aware of doze mode** and background execution limits
- **Consider using foreground services** for critical cache operations
- **Handle process termination** gracefully

## UWP Applications

### Configuration

```csharp
// In App.xaml.cs
protected override void OnLaunched(LaunchActivatedEventArgs e)
{
    AppBuilder.CreateSplatBuilder()
        .WithAkavacheCacheDatabase<SystemJsonSerializer>(builder =>
            builder.WithApplicationName("MyUwpApp")
               .WithSqliteProvider()        // REQUIRED: Explicit provider
               .WithSqliteDefaults());

    // Rest of initialization...
}
```

### UWP-Specific Considerations

#### Platform Architecture
- **Important**: Mark your application as `x86`, `x64`, or `ARM`, not `Any CPU`
- **SQLite native libraries** require specific architecture targeting

#### App Suspension and Termination
```csharp
// In App.xaml.cs
private async void OnSuspending(object sender, SuspendingEventArgs e)
{
    var deferral = e.SuspendingOperation.GetDeferral();
    try
    {
        await CacheDatabase.Flush();
    }
    finally
    {
        deferral.Complete();
    }
}
```

#### Package.appxmanifest Considerations
```xml
<Package>
  <!-- Ensure appropriate capabilities are declared -->
  <Capabilities>
    <Capability Name="internetClient" />
    <!-- Add others as needed -->
  </Capabilities>
</Package>
```

## Windows Store (MSIX) Apps

A Windows Store or other MSIX app loses its cached data on each update unless it calls `WithLegacyFileLocation()`.

By default, Akavache keeps its databases in isolated storage. On Windows, the UserAccount, Secure and settings caches use `IsolatedStorageFile.GetUserStoreForAssembly()`, and LocalMachine uses `GetMachineStoreForAssembly()`. .NET picks those folders from the app assembly's identity. For an assembly without a strong name, that identity includes where the assembly is installed. An MSIX update installs the app into a new versioned folder, such as `C:\Program Files\WindowsApps\MyPublisher.MyApp_1.0.1.0_x64__abc123`, so the next version gets a new, empty store.

`WithLegacyFileLocation()` keeps the databases in a folder under `%LOCALAPPDATA%` or `%APPDATA%` named after your application name. That folder does not depend on the install folder, so it stays the same across updates:

```csharp
AppBuilder.CreateSplatBuilder()
    .WithAkavacheCacheDatabase<SystemJsonSerializer>(
        builder => builder
            .WithLegacyFileLocation()
            .WithSqliteProvider()
            .WithSqliteDefaults(),
        "MyApp");
```

Despite its name, `WithLegacyFileLocation()` is the right choice for new Windows apps that update in place. Set it before the first release. An app that already shipped with the default location keeps each version's data in that version's own isolated store, and switching starts from an empty cache.

The same applies to any Windows app whose install folder changes on update, such as an app that installs each version into its own versioned folder.

## Cross-Platform Considerations

### DateTime Handling
`SystemJsonSerializer` writes dates as ISO 8601 text and reads back the same instant, so a cached value behaves the same on every platform. You do not need to configure anything. Store a `DateTimeOffset`, or a `DateTime` whose `Kind` is `Utc`, in your cached types:

```csharp
public sealed record SyncState(DateTimeOffset LastSyncedAt, DateTime CreatedUtc);

await CacheDatabase.UserAccount.InsertObject("sync", new SyncState(DateTimeOffset.UtcNow, DateTime.UtcNow));
```

`UseForcedDateTimeKind` is a legacy setting. It converts the `DateTimeKind` of values read by the Newtonsoft.Json and BSON serializers, which is only useful if you must read data that older versions saved with the wrong kind. `SystemJsonSerializer` ignores it for properties inside your types, so leave it out of new System.Text.Json apps.

### File Path Considerations
```csharp
// Let Akavache handle platform-specific paths
// Don't hardcode file paths - use the defaults or platform-appropriate methods
```

### Serialization Differences
```csharp
// Use consistent serialization across platforms
// System.Text.Json is recommended for new projects
// Newtonsoft.Json for maximum compatibility
```

### Performance Characteristics by Platform

| Platform | SQLite Performance | File I/O | Memory Constraints | Network |
|----------|-------------------|----------|--------------------|---------|
| **iOS** | Good | Restricted | High | Good |
| **Android** | Good | Restricted | Medium | Good |
| **Windows** | Excellent | Flexible | Low | Excellent |
| **macOS** | Excellent | Flexible | Low | Excellent |
| **UWP** | Good | Sandboxed | Medium | Good |

## Platform-Specific Package Requirements

### iOS/macOS Additional Packages
```xml
<!-- For image caching on iOS/macOS -->
<PackageReference Include="Akavache.Drawing" Version="11.1.*" />
```

### Android Additional Packages
```xml
<!-- For encrypted storage on Android -->
<PackageReference Include="Akavache.EncryptedSqlite3" Version="11.1.*" />
```

### Windows-Specific Features
```xml
<!-- For Windows-specific drawing features -->
<PackageReference Include="Akavache.Drawing" Version="11.1.*" />
```

## Testing Across Platforms

### Platform-Specific Unit Tests
```csharp
[TestFixture]
public class PlatformSpecificTests
{
    [Test]
    [Platform(Include = "iOS")]
    public async Task iOS_Specific_Behavior_Test()
    {
        // iOS-specific test logic
    }
    
    [Test]
    [Platform(Include = "Android")]
    public async Task Android_Specific_Behavior_Test()
    {
        // Android-specific test logic
    }
}
```

### Cross-Platform Integration Tests
```csharp
[TestFixture]
public class CrossPlatformTests
{
    [Test]
    public async Task Data_Should_Be_Consistent_Across_Platforms()
    {
        // Test that data stored on one platform can be read on another
        var testData = new TestModel { Id = 1, Name = "Test" };
        
        await CacheDatabase.UserAccount.InsertObject("test", testData);
        var retrieved = await CacheDatabase.UserAccount.GetObject<TestModel>("test");
        
        Assert.AreEqual(testData.Name, retrieved.Name);
    }
}
```

## Troubleshooting Platform Issues

### Common Platform-Specific Problems

#### iOS
- **"SQLite library not found"** - Ensure proper architecture targeting
- **"Keychain access denied"** - Check app entitlements and permissions
- **"Cache data missing after app update"** - Check backup/restore settings

#### Android
- **"Database is locked"** - Ensure proper app lifecycle handling
- **"Permission denied"** - Verify cache directory permissions
- **"ProGuard stripped types"** - Add proper keep rules

#### Windows/UWP
- **"Architecture mismatch"** - Set specific platform target (x86/x64/ARM)
- **"Access denied to cache directory"** - Check Windows permissions
- **"App suspension data loss"** - Implement proper suspension handling
- **"Cache data missing after a Store update"** - Call `WithLegacyFileLocation()`; see [Windows Store (MSIX) Apps](#windows-store-msix-apps)

### Platform-Specific Debugging
```csharp
public class PlatformCacheDebugger
{
    public static void LogPlatformInfo()
    {
        Console.WriteLine($"Platform: {Environment.OSVersion}");
        Console.WriteLine($"Cache directory: {CacheDatabase.GetCacheDirectory()}");
        Console.WriteLine($"Available disk space: {GetAvailableDiskSpace()}");
    }
}
```

## Best Practices Summary

1. **Initialize early** in the application lifecycle
2. **Handle suspension/termination** properly on mobile platforms
3. **Store `DateTimeOffset` or UTC `DateTime` values** for cross-platform consistency
4. **Test on all target platforms** - behavior can vary significantly
5. **Respect platform conventions** for file storage and security
6. **Monitor platform-specific constraints** like memory and storage limits
7. **Handle platform-specific exceptions** gracefully
8. **Use appropriate cache types** based on platform characteristics

## .NET Framework

### Supported Versions

Akavache V11.1 supports **.NET Framework 4.7 to 4.8.1**.

### Configuration

```csharp
// In Application_Start or Main method
public void ConfigureAkavache()
{
    AppBuilder.CreateSplatBuilder()
        .WithAkavacheCacheDatabase<SystemJsonSerializer>(builder =>
            builder.WithApplicationName("MyNetFrameworkApp")
               .WithSqliteProvider()        // REQUIRED: Explicit provider
               .WithSqliteDefaults());
}
```

### .NET Framework Considerations

#### System.Text.Json Support
- **Package Installation**: System.Text.Json is available via NuGet package for .NET Framework 4.7+
- **Performance**: Full performance benefits available on .NET Framework
- **Compatibility**: All serialization features work identically to .NET 10+

#### Package Dependencies
```xml
<!-- Required packages for .NET Framework -->
<PackageReference Include="Akavache.Sqlite3" Version="11.1.*" />
<PackageReference Include="Akavache.SystemTextJson" Version="11.1.*" />
<PackageReference Include="System.Text.Json" Version="9.0.0" />
```

#### Thread Safety and Synchronization Context
```csharp
// Ensure proper async context in .NET Framework applications
public async Task CacheOperation()
{
    // Use ConfigureAwait(false) to avoid deadlocks
    var data = await CacheDatabase.UserAccount
        .GetObject<MyData>("key")
        .ConfigureAwait(false);
}
```

#### Application Lifecycle
- **Proper shutdown**: Call `CacheDatabase.Shutdown()` during application exit
- **App.config considerations**: No special configuration required
- **File permissions**: Ensure appropriate file system permissions for cache directories

## Next Steps

- [Review basic operations](./basic-operations.md)
- [Explore performance optimization](./performance.md)
- [Check troubleshooting guide](./troubleshooting/troubleshooting-guide.md)
- [See best practices guide](./best-practices.md)
