// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Integration.Tests;
#else
namespace Akavache.Integration.Tests;
#endif

/// <summary>Properties for date-converter selection and wrapped naming policies.</summary>
public partial class NewtonsoftDateTimeContractResolverTests
{
    /// <summary>A wrapped resolver retains member names while resolving a converter for each date type.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task WrappedResolverShouldPreserveNamesAndSupplyDateConverters() =>
        Gen.Select(Gen.OneOf(typeof(DateTime), typeof(DateTime?), typeof(DateTimeOffset), typeof(DateTimeOffset?)), Gen.Bool)
            .SampleAsync(async static sample =>
            {
                var (dateType, camelCase) = sample;
                var naming = camelCase ? new Newtonsoft.Json.Serialization.CamelCaseNamingStrategy() : null;
                var wrapped = new Newtonsoft.Json.Serialization.DefaultContractResolver { NamingStrategy = naming };
                var resolver = new NewtonsoftDateTimeContractResolver(wrapped, null);
                var model = (Newtonsoft.Json.Serialization.JsonObjectContract)resolver.ResolveContract(typeof(SerializerTestModel));
                var expectedName = camelCase ? "name" : nameof(SerializerTestModel.Name);
                var converter = resolver.ResolveContract(dateType).Converter;
                var underlying = Nullable.GetUnderlyingType(dateType) ?? dateType;

                await Assert.That(model.Properties.Any(property => property.PropertyName == expectedName)).IsTrue();
                await Assert.That(converter?.GetType()).IsEqualTo(underlying == typeof(DateTime)
                    ? typeof(NewtonsoftDateTimeTickConverter)
                    : typeof(NewtonsoftDateTimeOffsetTickConverter));
            });
}
