// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if !NET10_0_OR_GREATER
using System.Runtime.CompilerServices;
#endif
using System.Text.RegularExpressions;

#if REACTIVE_SHIM
namespace Akavache.Reactive.SystemTextJson;
#else
namespace Akavache.SystemTextJson;
#endif

/// <summary>
/// Supplies the <c>"Date":(\d{15,})</c> regex that recognises tick-based BSON date fields.
/// .NET 10+ gets it from the <c>[GeneratedRegex]</c> source generator; .NET Framework, which has
/// no generator for it, falls back to a compiled instance built once at type initialisation. Both
/// branches match exactly the same pattern.
/// </summary>
public partial class SystemJsonBsonSerializer
{
    /// <summary>Upper bound on a single date-field match, so a hostile payload cannot stall the scan.</summary>
    private const int DateRegexTimeoutMilliseconds = 1000;

#if NET10_0_OR_GREATER
    /// <summary>Gets a regular expression matching tick-based BSON date fields.</summary>
    /// <returns>A regular expression matching tick-based date representations.</returns>
    [GeneratedRegex(
        """
        "Date":(\d{15,})
        """,
        RegexOptions.CultureInvariant,
        DateRegexTimeoutMilliseconds)]
    private static partial Regex GetDateRegex();
#else
    /// <summary>Compiled fallback regex matching tick-based BSON date fields.</summary>
    private static readonly Regex DateRegex = new(
        """
        "Date":(\d{15,})
        """,
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(DateRegexTimeoutMilliseconds));

    /// <summary>Gets a regular expression matching tick-based BSON date fields.</summary>
    /// <returns>A regular expression matching tick-based date representations.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Regex GetDateRegex() => DateRegex;
#endif
}
