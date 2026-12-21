// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis.Execution;
using Microsoft.CodeAnalysis.Serialization;
using Microsoft.CodeAnalysis.Test.Utilities;
using Roslyn.Test.Utilities;
using Roslyn.Utilities;
using Xunit;

namespace Microsoft.CodeAnalysis.CSharp.UnitTests.Serialization
{
    [UseExportProvider]
    public sealed class OptionsSerializationTests
    {
        [Fact]
        public void FriendAccessibleAssemblyPublicKeysRoundTrip()
        {
            var key = ImmutableArray.Create<byte>(1, 2, 3);
            var options = new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                friendAccessibleAssemblyPublicKeys: new[]
                {
                    new KeyValuePair<string, ImmutableHashSet<ImmutableArray<byte>>>(
                        "Giver",
                        ImmutableHashSet.Create<ImmutableArray<byte>>(key, ImmutableArray<byte>.Empty)),
                });

            using (var workspace = new AdhocWorkspace())
            {
                var service = workspace.Services.GetLanguageServices(LanguageNames.CSharp).GetService<IOptionsSerializationService>();

                using (var stream = new MemoryStream())
                {
                    var writer = new ObjectWriter(stream);
                    service.WriteTo(options, writer, CancellationToken.None);
                    stream.Position = 0;

                    var reader = ObjectReader.TryGetReader(stream);
                    var serializedOptions = (CSharpCompilationOptions)service.ReadCompilationOptionsFrom(reader, CancellationToken.None);

                    var keys = serializedOptions.FriendAccessibleAssemblyPublicKeys["GIVER"];
                    Assert.Equal(2, keys.Count);
                    Assert.Contains(keys, k => k.IsDefaultOrEmpty);
                    Assert.Contains(keys, k => Enumerable.SequenceEqual(k, key));
                }
            }
        }
    }
}
