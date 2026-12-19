// Copyright (c) Microsoft.  All Rights Reserved.  Licensed under the Apache License, Version 2.0.  See License.txt in the project root for license information.

#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Microsoft.CodeAnalysis
{
    internal interface IAssemblySymbolInternal : IAssemblySymbol
    {
        Version? AssemblyVersionPattern { get; }

        IEnumerable<ImmutableArray<byte>> GetFriendAccessibleAssemblyPublicKeys(string simpleName);

        IEnumerable<string> GetFriendAccessibleAssemblyNames();
    }
}
