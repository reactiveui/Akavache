// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

#if REACTIVE_SHIM
namespace Akavache.Reactive.SystemTextJson;
#else
namespace Akavache.SystemTextJson;
#endif

/// <summary>Provides extension methods for configuring Akavache to use System.Text.Json serialization.</summary>
public static class AkavacheBuilderExtensions
{
    /// <summary>Extension members for <c>IAkavacheBuilder</c>.</summary>
    /// <param name="builder">The Akavache builder to configure.</param>
    extension(IAkavacheBuilder builder)
    {
        /// <summary>Configures the builder to use System.Text.Json serialization with default options.</summary>
        /// <returns>The builder instance for fluent configuration.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/> is null.</exception>
        public IAkavacheBuilder WithSerializerSystemTextJson()
        {
            ArgumentExceptionHelper.ThrowIfNull(builder);

            _ = builder.WithSerializer<SystemJsonSerializer>();
            UniversalSerializer.RegisterSerializer(static () => new SystemJsonSerializer());
            return builder;
        }

        /// <summary>Configures the builder to use System.Text.Json serialization with custom options.</summary>
        /// <param name="settings">The JSON serializer options to use for customizing serialization behavior.</param>
        /// <returns>The builder instance for fluent configuration.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/> or <paramref name="settings"/> is null.</exception>
        public IAkavacheBuilder WithSerializerSystemTextJson(JsonSerializerOptions settings)
        {
            ArgumentExceptionHelper.ThrowIfNull(builder);
            ArgumentExceptionHelper.ThrowIfNull(settings);

            _ = builder.WithSerializer(() => new SystemJsonSerializer { Options = settings });
            UniversalSerializer.RegisterSerializer(() => new SystemJsonSerializer { Options = settings });
            return builder;
        }

        /// <summary>Configures the shared JSON serializer to resolve declared types from a source-generated context.</summary>
        /// <param name="context">The context containing the metadata for all types serialized by this builder.</param>
        /// <returns>The builder instance for fluent configuration.</returns>
        public IAkavacheBuilder WithSerializerSystemTextJsonContext(JsonSerializerContext context)
        {
            ArgumentExceptionHelper.ThrowIfNull(builder);
            ArgumentExceptionHelper.ThrowIfNull(context);

            SystemJsonSerializer CreateSerializer() => new() { Context = context, Options = context.Options };

            _ = builder.WithSerializer(CreateSerializer);
            UniversalSerializer.RegisterSerializer(CreateSerializer);
            return builder;
        }

        /// <summary>Configures the builder to use System.Text.Json serialization with options configured through a delegate.</summary>
        /// <param name="configure">Action to configure the JSON serializer options.</param>
        /// <returns>The builder instance for fluent configuration.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/> or <paramref name="configure"/> is null.</exception>
        public IAkavacheBuilder UseSystemTextJsonSerializer(Action<JsonSerializerOptions> configure)
        {
            ArgumentExceptionHelper.ThrowIfNull(builder);
            ArgumentExceptionHelper.ThrowIfNull(configure);

            var settings = new SystemJsonSerializer().GetEffectiveOptions();
            configure(settings);
            _ = builder.WithSerializer(() => new SystemJsonSerializer { Options = settings });
            UniversalSerializer.RegisterSerializer(() => new SystemJsonSerializer { Options = settings });
            return builder;
        }
    }
}
