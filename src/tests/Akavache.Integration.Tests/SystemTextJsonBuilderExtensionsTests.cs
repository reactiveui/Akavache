// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Tests for Akavache.SystemTextJson.AkavacheBuilderExtensions.</summary>
[System.Diagnostics.DebuggerDisplay("{ToString(),nq}")]
[Category("Akavache")]
public class SystemTextJsonBuilderExtensionsTests
{
    /// <summary>Stock options used where the call is expected to fail argument validation before the options are read.</summary>
    private static readonly JsonSerializerOptions DefaultSerializerOptions = new();

    /// <summary>Options carrying a non-default setting, used to prove custom options reach the registered serializer.</summary>
    private static readonly JsonSerializerOptions IndentedSerializerOptions = new() { WriteIndented = true };

    /// <summary>Tests WithSerializerSystemTextJson() throws on null builder.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task WithSerializerSystemTextJsonShouldThrowOnNullBuilder() =>
        await Assert.That(static () => SystemTextJson.AkavacheBuilderExtensions.WithSerializerSystemTextJson(null!))
            .Throws<ArgumentNullException>();

    /// <summary>Tests WithSerializerSystemTextJson() registers serializer.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task WithSerializerSystemTextJsonShouldRegisterSerializer()
    {
        var builder = CreateBuilder("WithSerializerSystemTextJsonDefault");
        var result = builder.WithSerializerSystemTextJson();

        await Assert.That(result).IsSameReferenceAs(builder);
        await Assert.That(builder.SerializerTypeName).IsNotNull();
    }

    /// <summary>Tests WithSerializerSystemTextJson(settings) throws on null builder.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task WithSerializerSystemTextJsonSettingsShouldThrowOnNullBuilder() =>
        await Assert.That(static () => SystemTextJson.AkavacheBuilderExtensions.WithSerializerSystemTextJson(null!, DefaultSerializerOptions))
            .Throws<ArgumentNullException>();

    /// <summary>Tests WithSerializerSystemTextJson(settings) throws on null settings.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task WithSerializerSystemTextJsonSettingsShouldThrowOnNullSettings()
    {
        var builder = CreateBuilder("WithSerializerSystemTextJsonNullSettings");
        await Assert.That(() => builder.WithSerializerSystemTextJson(null!))
            .Throws<ArgumentNullException>();
    }

    /// <summary>Tests WithSerializerSystemTextJson(settings) registers serializer.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task WithSerializerSystemTextJsonSettingsShouldRegisterSerializer()
    {
        var builder = CreateBuilder("WithSerializerSystemTextJsonSettings");
        var result = builder.WithSerializerSystemTextJson(IndentedSerializerOptions);

        await Assert.That(result).IsSameReferenceAs(builder);
        await Assert.That(builder.SerializerTypeName).IsNotNull();
    }

    /// <summary>Uses the configured generated metadata for the shared serializer and rejects unregistered types.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task WithSerializerSystemTextJsonContextShouldUseGeneratedMetadata()
    {
        var builder = CreateBuilder("WithSerializerSystemTextJsonContext");
        _ = builder.WithSerializerSystemTextJsonContext(SerializerTestContext.Default);

        var serializer = builder.Serializer!;
        var bytes = serializer.Serialize("generated");
        await Assert.That(serializer.Deserialize<string>(bytes)).IsEqualTo("generated");
        await Assert.That(() => serializer.Serialize(Guid.Empty)).Throws<NotSupportedException>();
    }

    /// <summary>Tests UseSystemTextJsonSerializer(configure) throws on null builder.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task UseSystemTextJsonSerializerConfigureShouldThrowOnNullBuilder()
    {
        Action<JsonSerializerOptions> configure = static _ => { };
        await Assert.That(() => SystemTextJson.AkavacheBuilderExtensions.UseSystemTextJsonSerializer(null!, configure))
            .Throws<ArgumentNullException>();
    }

    /// <summary>Tests UseSystemTextJsonSerializer(configure) throws on null configure.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task UseSystemTextJsonSerializerConfigureShouldThrowOnNullConfigure()
    {
        var builder = CreateBuilder("UseSystemTextJsonSerializerNullConfigure");
        await Assert.That(() => builder.UseSystemTextJsonSerializer(null!))
            .Throws<ArgumentNullException>();
    }

    /// <summary>Tests UseSystemTextJsonSerializer(configure) invokes configure.</summary>
    /// <returns>A task.</returns>
    [Test]
    public async Task UseSystemTextJsonSerializerConfigureShouldInvokeAction()
    {
        var builder = CreateBuilder("UseSystemTextJsonSerializerConfigure");
        var configureInvoked = false;
        var result = builder.UseSystemTextJsonSerializer(o =>
        {
            configureInvoked = true;
            o.WriteIndented = true;
        });

        await Assert.That(result).IsSameReferenceAs(builder);
        await Assert.That(configureInvoked).IsTrue();
    }

    /// <summary>
    /// Tests that the <c>static () =&gt;</c> factory lambdas registered by each
    /// <c>WithSerializerSystemTextJson</c>/<c>UseSystemTextJsonSerializer</c> overload
    /// actually execute when <see cref="UniversalSerializer.GetAvailableAlternativeSerializers"/>
    /// enumerates them.
    /// </summary>
    /// <returns>A task.</returns>
    [Test]
    [TestExecutor<AkavacheTestExecutor>]
    public async Task WithSerializerSystemTextJsonVariantsShouldExecuteRegisteredFactoryLambdas()
    {
        UniversalSerializer.ResetCaches();

        var builder = CreateBuilder("WithSerializerSystemTextJsonVariantsFactoryExec");
        _ = builder.WithSerializerSystemTextJson();
        _ = builder.WithSerializerSystemTextJson(IndentedSerializerOptions);
        _ = builder.UseSystemTextJsonSerializer(static o => o.WriteIndented = true);

        // Pass a primary that isn't SystemJsonSerializer so the registered factories
        // are kept in the alternatives list and therefore invoked.
        var alternatives = UniversalSerializer.GetAvailableAlternativeSerializers(new NewtonsoftSerializer());

        await Assert.That(alternatives.Count).IsGreaterThanOrEqualTo(1);

        UniversalSerializer.ResetCaches();
    }

    /// <summary>Creates a fresh <see cref="IAkavacheBuilder"/> with a unique application name.</summary>
    /// <param name="applicationName">The application name used for builder isolation.</param>
    /// <returns>A new builder instance.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static IAkavacheBuilder CreateBuilder(string applicationName) =>
        CacheDatabase.CreateBuilder(applicationName);
}
