// Copyright (c) Microsoft.  All Rights Reserved.  Licensed under the Apache License, Version 2.0.  See License.txt in the project root for license information.

#nullable enable

using System;
using System.Reflection;

namespace Microsoft.CodeAnalysis
{
    internal interface ISourceAssemblySymbolInternal : ISourceAssemblySymbol
    {
        AssemblyFlags AssemblyFlags { get; }

        /// <summary>
        /// The contents of the AssemblySignatureKeyAttribute
        /// </summary>
        string? SignatureKey { get; }

        AssemblyHashAlgorithm HashAlgorithm { get; }

        Version? AssemblyVersionPattern { get; }

        /// <summary>
        /// True if this assembly declares any <c>InternalsVisibleTo</c> friend. This determines
        /// whether warnings for unused internal members are suppressed and whether internals are
        /// included in nullable public-only metadata. Reference assemblies always preserve internal
        /// members because a consumer can declare <c>InternalsVisibleFrom</c> access to them.
        /// </summary>
        bool InternalsAreVisible { get; }
    }
}
