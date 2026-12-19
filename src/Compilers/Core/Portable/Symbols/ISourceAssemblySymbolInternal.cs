// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System.Reflection;

namespace Microsoft.CodeAnalysis.Symbols
{
    internal interface ISourceAssemblySymbolInternal : IAssemblySymbolInternal
    {
        AssemblyFlags AssemblyFlags { get; }

        /// <summary>
        /// The contents of the AssemblySignatureKeyAttribute
        /// </summary>
        string? SignatureKey { get; }

        AssemblyHashAlgorithm HashAlgorithm { get; }

        /// <summary>
        /// True if this assembly declares any <c>InternalsVisibleTo</c> friend. This determines
        /// whether warnings for unused internal members are suppressed and whether internals are
        /// included in nullable public-only metadata. Reference assemblies always preserve internal
        /// members because a consumer can declare <c>InternalsVisibleFrom</c> access to them.
        /// </summary>
        bool InternalsAreVisible { get; }
    }
}
