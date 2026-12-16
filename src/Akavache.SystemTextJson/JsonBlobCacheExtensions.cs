// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json.Serialization.Metadata;

#if REACTIVE_SHIM
namespace Akavache.Reactive.SystemTextJson;
#else
namespace Akavache.SystemTextJson;
#endif

/// <summary>Reads and writes cached JSON using caller-supplied serialization metadata.</summary>
/// <remarks>These overloads store UTF-8 JSON using the supplied metadata and share the existing typed cache keys.</remarks>
public static class JsonBlobCacheExtensions
{
    /// <summary>Extension members for a blob cache.</summary>
    /// <param name="blobCache">The cache to read or write.</param>
    extension(IBlobCache blobCache)
    {
        /// <summary>Inserts an object using JSON metadata.</summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="jsonTypeInfo">The JSON metadata for the value.</param>
        /// <param name="key">The cache key.</param>
        /// <param name="value">The value to store.</param>
        /// <returns>An observable that signals completion.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxVoid> InsertObject<T>(JsonTypeInfo<T> jsonTypeInfo, string key, T value) =>
            blobCache.InsertObject(key, value, null, jsonTypeInfo);

        /// <summary>Inserts an object using JSON metadata with an absolute expiration.</summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="key">The cache key.</param>
        /// <param name="value">The value to store.</param>
        /// <param name="absoluteExpiration">The expiration time, or <see langword="null"/> for no expiration.</param>
        /// <param name="jsonTypeInfo">The JSON metadata for the value.</param>
        /// <returns>An observable that signals completion.</returns>
        public IObservable<RxVoid> InsertObject<T>(string key, T value, DateTimeOffset? absoluteExpiration, JsonTypeInfo<T> jsonTypeInfo)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            ArgumentExceptionHelper.ThrowIfNull(jsonTypeInfo);
            ArgumentValidation.ThrowIfNullOrWhiteSpace(key);

            var data = value is null ? [] : SystemJsonSerializer.SerializeAot(value, jsonTypeInfo);
            return blobCache.Insert(key, data, typeof(T), absoluteExpiration);
        }

        /// <summary>Inserts several typed objects using JSON metadata.</summary>
        /// <typeparam name="T">The type of the values.</typeparam>
        /// <param name="jsonTypeInfo">The JSON metadata for the values.</param>
        /// <param name="keyValuePairs">The keys and values to store.</param>
        /// <returns>An observable that signals completion.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IObservable<RxVoid> InsertObjects<T>(JsonTypeInfo<T> jsonTypeInfo, IEnumerable<KeyValuePair<string, T>> keyValuePairs) =>
            blobCache.InsertObjects(keyValuePairs, null, jsonTypeInfo);

        /// <summary>Inserts several typed objects using JSON metadata with an absolute expiration.</summary>
        /// <typeparam name="T">The type of the values.</typeparam>
        /// <param name="keyValuePairs">The keys and values to store.</param>
        /// <param name="absoluteExpiration">The expiration time, or <see langword="null"/> for no expiration.</param>
        /// <param name="jsonTypeInfo">The JSON metadata for the values.</param>
        /// <returns>An observable that signals completion.</returns>
        public IObservable<RxVoid> InsertObjects<T>(IEnumerable<KeyValuePair<string, T>> keyValuePairs, DateTimeOffset? absoluteExpiration, JsonTypeInfo<T> jsonTypeInfo)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            ArgumentExceptionHelper.ThrowIfNull(keyValuePairs);
            ArgumentExceptionHelper.ThrowIfNull(jsonTypeInfo);

            return blobCache.Insert(SerializeValues(keyValuePairs, jsonTypeInfo), typeof(T), absoluteExpiration);
        }

        /// <summary>Reads a cached object using JSON metadata.</summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="key">The cache key.</param>
        /// <param name="jsonTypeInfo">The JSON metadata for the value.</param>
        /// <returns>An observable that emits the cached value.</returns>
        public IObservable<T?> GetObject<T>(string key, JsonTypeInfo<T> jsonTypeInfo)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            ArgumentExceptionHelper.ThrowIfNull(jsonTypeInfo);
            ArgumentValidation.ThrowIfNullOrWhiteSpace(key);

            return blobCache.Get(key, typeof(T)).Select(data =>
                data is null
                    ? throw new KeyNotFoundException($"The key '{key}' was not found in the cache.")
                    : SystemJsonSerializer.DeserializeAot(data, jsonTypeInfo));
        }

        /// <summary>Reads several cached objects using JSON metadata.</summary>
        /// <typeparam name="T">The type of the values.</typeparam>
        /// <param name="keys">The cache keys to look up.</param>
        /// <param name="jsonTypeInfo">The JSON metadata for the values.</param>
        /// <returns>An observable that emits the keys and non-null values found in the cache.</returns>
        public IObservable<KeyValuePair<string, T>> GetObjects<T>(IEnumerable<string> keys, JsonTypeInfo<T> jsonTypeInfo)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            ArgumentExceptionHelper.ThrowIfNull(keys);
            ArgumentExceptionHelper.ThrowIfNull(jsonTypeInfo);

            return blobCache.Get(keys, typeof(T))
                .Select(pair => (pair.Key, Value: SystemJsonSerializer.DeserializeAot(pair.Value, jsonTypeInfo)))
                .WhereSelect(static pair => pair.Value is not null, static pair => new KeyValuePair<string, T>(pair.Key, pair.Value!));
        }

        /// <summary>Reads all cached objects of the given type using JSON metadata.</summary>
        /// <typeparam name="T">The type of the values.</typeparam>
        /// <param name="jsonTypeInfo">The JSON metadata for the values.</param>
        /// <returns>An observable that emits the objects of the requested type.</returns>
        public IObservable<T> GetAllObjects<T>(JsonTypeInfo<T> jsonTypeInfo)
        {
            ArgumentExceptionHelper.ThrowIfNull(blobCache);
            ArgumentExceptionHelper.ThrowIfNull(jsonTypeInfo);

            return blobCache.GetAll(typeof(T)).TrySelect(pair => SystemJsonSerializer.DeserializeAot(pair.Value, jsonTypeInfo));
        }

        /// <summary>Reads a cached object or creates and stores it using JSON metadata.</summary>
        /// <typeparam name="T">The type of the value.</typeparam>
        /// <param name="key">The cache key.</param>
        /// <param name="fetchFunc">The function that creates the value if it cannot be read from the cache.</param>
        /// <param name="jsonTypeInfo">The JSON metadata for the value.</param>
        /// <returns>An observable that emits the existing or created value.</returns>
        public IObservable<T?> GetOrCreateObject<T>(string key, Func<T> fetchFunc, JsonTypeInfo<T> jsonTypeInfo)
        {
            ArgumentExceptionHelper.ThrowIfNull(fetchFunc);

            return blobCache.GetObject(key, jsonTypeInfo).Catch<T?, Exception>(_ =>
            {
                var value = fetchFunc();
                return blobCache.InsertObject(jsonTypeInfo, key, value).Select<RxVoid, T?>(_ => value);
            });
        }
    }

    /// <summary>Serializes the values as the cache enumerates the pairs.</summary>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <param name="keyValuePairs">The keys and values to store.</param>
    /// <param name="jsonTypeInfo">The JSON metadata for the values.</param>
    /// <returns>The pairs with their serialized values.</returns>
    internal static IEnumerable<KeyValuePair<string, byte[]>> SerializeValues<T>(
        IEnumerable<KeyValuePair<string, T>> keyValuePairs,
        JsonTypeInfo<T> jsonTypeInfo)
    {
        foreach (var pair in keyValuePairs)
        {
            yield return new(pair.Key, SystemJsonSerializer.SerializeAot(pair.Value, jsonTypeInfo));
        }
    }
}
