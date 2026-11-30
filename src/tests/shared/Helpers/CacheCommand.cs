// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests.Helpers;
#else
namespace Akavache.Tests.Helpers;
#endif

/// <summary>One generated blob cache command.</summary>
/// <param name="Kind">What the command does.</param>
/// <param name="Keys">The keys it touches.</param>
/// <param name="TypeIndex">The type index, where zero means untyped.</param>
/// <param name="Bulk">Whether it uses the multi-key overload.</param>
/// <param name="ExpiryMode">How the expiry relates to the current time.</param>
/// <param name="Seed">Seed for the payload bytes and the clock advance.</param>
internal sealed record CacheCommand(
    CacheCommandKind Kind,
    IReadOnlyList<string> Keys,
    int TypeIndex,
    bool Bulk,
    int ExpiryMode,
    int Seed)
{
    /// <summary>Expiry mode: no expiry.</summary>
    internal const int ExpiryNone = 0;

    /// <summary>Expiry mode: one second in the past.</summary>
    internal const int ExpiryPast = 1;

    /// <summary>Expiry mode: exactly now.</summary>
    internal const int ExpiryNow = 2;

    /// <summary>Expiry mode: ten seconds ahead.</summary>
    internal const int ExpirySoon = 3;

    /// <summary>Expiry mode: one day ahead.</summary>
    internal const int ExpiryLater = 4;

    /// <summary>Seconds ahead used by <see cref="ExpirySoon"/>.</summary>
    private const int SoonSeconds = 10;

    /// <summary>Number of different payload lengths.</summary>
    private const int PayloadLengths = 4;

    /// <summary>Number of different clock advances.</summary>
    private const int AdvanceRange = 21;

    /// <summary>Gets a value indicating whether the command uses a type.</summary>
    internal bool Typed => TypeIndex != 0;

    /// <summary>Gets how many seconds an advance command moves the clock.</summary>
    internal int AdvanceSeconds => Seed % AdvanceRange;

    /// <summary>Maps a type index to a type.</summary>
    /// <param name="typeIndex">The index, where one or higher selects a type.</param>
    /// <returns>The type.</returns>
    internal static Type TypeFor(int typeIndex) => typeIndex == 1 ? typeof(string) : typeof(int);

    /// <summary>Resolves the expiry mode against a reference time.</summary>
    /// <param name="now">The reference time.</param>
    /// <returns>The absolute expiry, or <see langword="null"/>.</returns>
    internal DateTimeOffset? ExpiryFrom(DateTimeOffset now) => ExpiryMode switch
    {
        ExpiryNone => null,
        ExpiryPast => now - TimeSpan.FromSeconds(1),
        ExpiryNow => now,
        ExpirySoon => now + TimeSpan.FromSeconds(SoonSeconds),
        _ => now + TimeSpan.FromDays(1),
    };

    /// <summary>Describes the command for failure messages, listing the keys that records print only as a type name.</summary>
    /// <returns>The description.</returns>
    internal string Describe() => $"{Kind} keys=[{string.Join(',', Keys)}] type={TypeIndex} bulk={Bulk} expiry={ExpiryMode} seed={Seed}";

    /// <summary>Builds the payload for the key at the given position, sometimes empty.</summary>
    /// <param name="index">The position of the key in the command.</param>
    /// <returns>The payload.</returns>
    internal byte[] PayloadFor(int index)
    {
        var payload = new byte[(Seed + index) % PayloadLengths];
        Array.Fill(payload, (byte)(Seed ^ index));
        return payload;
    }
}
