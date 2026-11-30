// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

#if REACTIVE_SHIM
namespace Akavache.Reactive.Tests.Helpers;
#else
namespace Akavache.Tests.Helpers;
#endif

/// <summary>The kinds of blob cache command the model-based property tests generate.</summary>
internal enum CacheCommandKind
{
    /// <summary>Insert one key.</summary>
    Insert = 0,

    /// <summary>Insert several keys in one call.</summary>
    InsertBulk = 1,

    /// <summary>Read one key.</summary>
    GetOne = 2,

    /// <summary>Read several keys.</summary>
    GetMany = 3,

    /// <summary>Read every entry of a type.</summary>
    GetAll = 4,

    /// <summary>List keys.</summary>
    GetAllKeys = 5,

    /// <summary>Remove one or several keys.</summary>
    Invalidate = 6,

    /// <summary>Remove everything, or everything of a type.</summary>
    InvalidateAll = 7,

    /// <summary>Change the expiry of one or several keys.</summary>
    UpdateExpiration = 8,

    /// <summary>Compact the database.</summary>
    Vacuum = 9,

    /// <summary>Move the clock forward.</summary>
    Advance = 10,
}
