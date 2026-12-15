// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if !NET10_0_OR_GREATER
using System.Runtime.CompilerServices;
#endif
using System.Text.RegularExpressions;

#if REACTIVE_SHIM
namespace Akavache.Reactive.Helpers;
#else
namespace Akavache.Helpers;
#endif

/// <summary>
/// ISO 8601 regex partial for <see cref="DateTimeHelpers"/>. On .NET 10+ the <c>[GeneratedRegex]</c>
/// source generator emits <see cref="Iso8601Regex"/> as a compiled, AOT-friendly state machine;
/// .NET Framework, which has no source generator for it, compile an equivalent regex once into a static
/// field and hand it back from the same method shape.
/// </summary>
internal static partial class DateTimeHelpers
{
    /// <summary>Upper bound on a single ISO 8601 match, so a hostile payload cannot stall the scan.</summary>
    private const int Iso8601RegexTimeoutMilliseconds = 1000;

#if NET10_0_OR_GREATER
    /// <summary>Source-generated regex matching ISO 8601 timestamps inside arbitrary payloads.</summary>
    /// <returns>The compiled regex.</returns>
    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}", RegexOptions.CultureInvariant, Iso8601RegexTimeoutMilliseconds)]
    private static partial Regex Iso8601Regex();
#else
    /// <summary>Compiled fallback regex matching ISO 8601 timestamps inside arbitrary payloads.</summary>
    private static readonly Regex _iso8601Regex = new(
        @"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(Iso8601RegexTimeoutMilliseconds));

    /// <summary>Returns the compiled ISO 8601 regex.</summary>
    /// <returns>The compiled regex.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Regex Iso8601Regex() => _iso8601Regex;
#endif
}
