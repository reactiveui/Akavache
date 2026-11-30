// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Settings.Tests;
#else
namespace Akavache.Settings.Tests;
#endif

/// <summary>Properties for persistence of typed settings.</summary>
public partial class SettingsStorageTests
{
    /// <summary>Property helpers report Value changes and initialize a fresh reader from the same cache.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task TypedSettingsShouldRoundTripAcrossInstances() =>
        Gen.Select(Gen.Int, Gen.Long, Gen.String.AlphaNumeric.Null(), Gen.Bool).SampleAsync(async static parts =>
        {
            var (number, large, text, flag) = parts;
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            using var ambient = SettingsBase.PushAmbientCache(cache);
            using var writer = new ViewSettings();
            List<string?> changed = [];
            writer.IntTest.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(writer.IntTest.Set(number))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(writer.LongTest.Set(large))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(writer.StringTest.Set(text))).IsNull();
            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(writer.BoolTest.Set(flag))).IsNull();
            await Assert.That(writer.IntTest.Value).IsEqualTo(number);
            await Assert.That(changed.Single()).IsEqualTo(nameof(writer.IntTest.Value));

            using var reader = new ViewSettings();
            await reader.InitializeAsync();
            await Assert.That((reader.IntTest.Value, reader.LongTest.Value, reader.StringTest.Value, reader.BoolTest.Value)).IsEqualTo(parts);
            var keys = await RecordingObserver<string>.CollectAsync(cache.GetAllKeys());
            await Assert.That(keys).IsEquivalentTo(["__ViewSettings__:IntTest", "__ViewSettings__:LongTest", "__ViewSettings__:StringTest", "__ViewSettings__:BoolTest"]);
        });

    /// <summary>Setting a storage property notifies once using the owning property's name.</summary>
    /// <returns>A task.</returns>
    [Test]
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public Task SettingAnObservablePropertyShouldNotifyOnce() =>
        Gen.String.AlphaNumeric.SampleAsync(async static value =>
        {
            using var cache = new InMemoryBlobCache(ImmediateSequencer.Instance, new SystemJsonSerializer());
            using var storage = new SettingsStreamAndPropertyTests.ObservableTestSettings(cache);
            List<string?> names = [];
            storage.PropertyChanged += (_, args) => names.Add(args.PropertyName);

            await Assert.That(await RecordingObserver<RxVoid>.RunAsync(storage.SetName(value))).IsNull();
            await Assert.That(names.Single()).IsEqualTo(nameof(storage.Name));
        });
}
