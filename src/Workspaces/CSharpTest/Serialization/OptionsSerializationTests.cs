// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable disable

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
        private static readonly ImmutableArray<byte> s_publicKey1 = ImmutableArray.Create<byte>(0x00, 0x01, 0x7f, 0x80, 0xfe, 0xff);
        private static readonly ImmutableArray<byte> s_publicKey2 = ImmutableArray.Create<byte>(0x10, 0x20, 0x30);

        [Fact]
        public void FriendAccessibleAssemblyPublicKeysRoundTrip()
        {
            var options = new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release,
                allowUnsafe: true,
                nullableContextOptions: NullableContextOptions.Enable,
                friendAccessibleAssemblyPublicKeys: new[]
                {
                    new KeyValuePair<string, ImmutableHashSet<ImmutableArray<byte>>>(
                        "Giver2",
                        ImmutableHashSet.Create<ImmutableArray<byte>>(s_publicKey2, ImmutableArray<byte>.Empty)),
                    new KeyValuePair<string, ImmutableHashSet<ImmutableArray<byte>>>(
                        "Giver1",
                        ImmutableHashSet.Create<ImmutableArray<byte>>(s_publicKey1, s_publicKey2)),
                    new KeyValuePair<string, ImmutableHashSet<ImmutableArray<byte>>>(
                        "NoKey",
                        ImmutableHashSet<ImmutableArray<byte>>.Empty),
                });

            var serializedOptions = RoundTrip(options);

            AssertFriendAccessibleAssemblyPublicKeysEqual(options, serializedOptions);
            Assert.Equal(OptimizationLevel.Release, serializedOptions.OptimizationLevel);
            Assert.True(serializedOptions.AllowUnsafe);
            Assert.Equal(NullableContextOptions.Enable, serializedOptions.NullableContextOptions);
        }

        [Fact]
        public void FriendAccessibleAssemblyPublicKeysRoundTrip_Empty()
        {
            var options = new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                optimizationLevel: OptimizationLevel.Release,
                allowUnsafe: true,
                nullableContextOptions: NullableContextOptions.Enable);
            Assert.Empty(options.FriendAccessibleAssemblyPublicKeys);

            var serializedOptions = RoundTrip(options);

            Assert.Empty(serializedOptions.FriendAccessibleAssemblyPublicKeys);
            Assert.Equal(OptimizationLevel.Release, serializedOptions.OptimizationLevel);
            Assert.True(serializedOptions.AllowUnsafe);
            Assert.Equal(NullableContextOptions.Enable, serializedOptions.NullableContextOptions);
        }

        [Fact]
        public void FriendAccessibleAssemblyPublicKeysSerializationIsOrderIndependent()
        {
            var first = new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                friendAccessibleAssemblyPublicKeys: new[]
                {
                    new KeyValuePair<string, ImmutableHashSet<ImmutableArray<byte>>>(
                        "Giver2",
                        ImmutableHashSet.Create<ImmutableArray<byte>>(s_publicKey2, ImmutableArray<byte>.Empty)),
                    new KeyValuePair<string, ImmutableHashSet<ImmutableArray<byte>>>(
                        "Giver1",
                        ImmutableHashSet.Create<ImmutableArray<byte>>(s_publicKey1, s_publicKey2)),
                });
            var second = new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                friendAccessibleAssemblyPublicKeys: new[]
                {
                    new KeyValuePair<string, ImmutableHashSet<ImmutableArray<byte>>>(
                        "Giver1",
                        ImmutableHashSet.Create<ImmutableArray<byte>>(s_publicKey2, s_publicKey1)),
                    new KeyValuePair<string, ImmutableHashSet<ImmutableArray<byte>>>(
                        "Giver2",
                        ImmutableHashSet.Create<ImmutableArray<byte>>(ImmutableArray<byte>.Empty, s_publicKey2)),
                });

            Assert.True(Serialize(first).SequenceEqual(Serialize(second)));
            AssertFriendAccessibleAssemblyPublicKeysEqual(first, RoundTrip(first));
            AssertFriendAccessibleAssemblyPublicKeysEqual(second, RoundTrip(second));
        }

        private static byte[] Serialize(CSharpCompilationOptions options)
        {
            using (var workspace = new AdhocWorkspace())
            {
                var service = workspace.Services.GetLanguageServices(LanguageNames.CSharp).GetService<IOptionsSerializationService>();

                using (var stream = new MemoryStream())
                {
                    var writer = new ObjectWriter(stream);
                    service.WriteTo(options, writer, CancellationToken.None);
                    return stream.ToArray();
                }
            }
        }

        private static CSharpCompilationOptions RoundTrip(CSharpCompilationOptions options)
        {
            using (var workspace = new AdhocWorkspace())
            {
                var service = workspace.Services.GetLanguageServices(LanguageNames.CSharp).GetService<IOptionsSerializationService>();

                using (var stream = new MemoryStream(Serialize(options)))
                {
                    var reader = ObjectReader.TryGetReader(stream);
                    return (CSharpCompilationOptions)service.ReadCompilationOptionsFrom(reader, CancellationToken.None);
                }
            }
        }

        private static void AssertFriendAccessibleAssemblyPublicKeysEqual(
            CSharpCompilationOptions expected,
            CSharpCompilationOptions actual)
        {
            var expectedMap = expected.FriendAccessibleAssemblyPublicKeys;
            var actualMap = actual.FriendAccessibleAssemblyPublicKeys;
            Assert.Equal(expectedMap.Count, actualMap.Count);

            foreach (var pair in expectedMap)
            {
                var name = pair.Key;
                var expectedKeys = pair.Value;
                Assert.True(actualMap.TryGetValue(name.ToUpperInvariant(), out var actualKeys), $"Missing assembly '{name}'.");
                Assert.Equal(expectedKeys.Count, actualKeys.Count);
                foreach (var expectedKey in expectedKeys)
                {
                    Assert.Contains(actualKeys, actualKey => actualKey.SequenceEqual(expectedKey));
                }
            }
        }
    }
}
