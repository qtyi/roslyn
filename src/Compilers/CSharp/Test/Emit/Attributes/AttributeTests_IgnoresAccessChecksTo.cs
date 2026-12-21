// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Symbols;
using Microsoft.CodeAnalysis.CSharp.Symbols.Metadata.PE;
using Microsoft.CodeAnalysis.CSharp.Test.Utilities;
using Microsoft.CodeAnalysis.Test.Utilities;
using Roslyn.Test.Utilities;
using Xunit;

namespace Microsoft.CodeAnalysis.CSharp.UnitTests
{
    public class AttributeTests_IgnoresAccessChecksTo : CSharpTestBase
    {
        [Fact]
        public void ExplicitAttribute_FromSource()
        {
            var source = @"class A {}";
            var comp = CreateCompilation(source, references: new[] { MscorlibRef }, options: TestOptions.DebugDll.WithFriendAccessibleAssemblyPublicKeys("Other", ImmutableArray<byte>.Empty));
            comp.VerifyDiagnostics();
            CompileAndVerify(comp, symbolValidator: m => AssertIgnoresAccessChecksToAttribute(m.ContainingAssembly, includesAttributeDefinition: true, includesAttributeUse: true, publicDefinition: false));
        }

        [Fact]
        public void IgnoresAccessChecksTo_MultipleTargets()
        {
            var publicKey = SigningTestHelpers.PublicKey;
            var comp = CreateCompilation(
                @"class A {}",
                references: new[] { MscorlibRef },
                options: TestOptions.DebugDll.WithFriendAccessibleAssemblyPublicKeys(("Other", default), ("Other2", publicKey)));

            comp.VerifyDiagnostics();
            CompileAndVerify(comp, symbolValidator: m =>
            {
                var assembly = m.ContainingAssembly;
                AssertIgnoresAccessChecksToAttribute(assembly);

                var values = assembly.GetAttributes("System.Runtime.CompilerServices", "IgnoresAccessChecksToAttribute")
                    .Select(a => (string)a.CommonConstructorArguments[0].Value)
                    .OrderBy(v => v, StringComparer.Ordinal)
                    .ToArray();

                AssertEx.Equal(new[]
                {
                    "Other",
                    "Other2, PublicKey=" + AssemblyIdentity.PublicKeyToString(publicKey),
                }, values);
            });
        }

        [Fact]
        public void EmbeddedIgnoresAccessChecksTo_HasAttributeUsageMetadata()
        {
            var comp = CreateCompilation(
                @"class A {}",
                references: new[] { MscorlibRef },
                options: TestOptions.DebugDll.WithFriendAccessibleAssemblyPublicKeys("Other", ImmutableArray<byte>.Empty));

            comp.VerifyDiagnostics();
            CompileAndVerify(comp, symbolValidator: m =>
            {
                // The symbol validator reads symbols imported from the emitted metadata.
                var type = (NamedTypeSymbol)m.ContainingAssembly.GlobalNamespace.GetMember("System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute");
                Assert.NotNull(type);

                var usage = type.GetAttributeUsageInfo();
                Assert.True(usage.HasValidAttributeTargets);
                Assert.Equal(AttributeTargets.Assembly, usage.ValidTargets);
                Assert.True(usage.AllowMultiple);
                Assert.False(usage.Inherited);

                var attributeUsage = type.GetAttributes().Single(a => a.AttributeClass.Name == "AttributeUsageAttribute");
                Assert.Equal((int)AttributeTargets.Assembly, attributeUsage.CommonConstructorArguments[0].Value);
            });
        }

        [Fact]
        public void IgnoresAccessChecksTo_MultipleKeysForSameAssembly()
        {
            var publicKey = SigningTestHelpers.PublicKey;
            var publicKey2 = SigningTestHelpers.PublicKey2;
            var comp = CreateCompilation(
                @"class A {}",
                references: new[] { MscorlibRef },
                options: TestOptions.DebugDll.WithFriendAccessibleAssemblyPublicKeys(("Other", publicKey), ("Other", publicKey2), ("Another", default)));

            comp.VerifyDiagnostics();
            CompileAndVerify(comp, symbolValidator: m =>
            {
                var assembly = m.ContainingAssembly;
                AssertIgnoresAccessChecksToAttribute(assembly);

                var values = assembly.GetAttributes("System.Runtime.CompilerServices", "IgnoresAccessChecksToAttribute")
                    .Select(a => (string)a.CommonConstructorArguments[0].Value)
                    .ToArray();

                AssertEx.SetEqual(new[]
                {
                    "Another",
                    "Other, PublicKey=" + AssemblyIdentity.PublicKeyToString(publicKey),
                    "Other, PublicKey=" + AssemblyIdentity.PublicKeyToString(publicKey2),
                }, values);
            });
        }

        [Fact]
        public void IgnoresAccessChecksTo_NoFriendConfiguration()
        {
            var comp = CreateCompilation(@"class A {}", references: new[] { MscorlibRef });
            comp.VerifyDiagnostics();
            CompileAndVerify(comp, symbolValidator: m => AssertNoIgnoresAccessChecksToAttribute(m.ContainingAssembly));
        }

        [Fact]
        public void IgnoresAccessChecksTo_KeyOrderIsDeterministic()
        {
            var options = TestOptions.DebugDll.WithFriendAccessibleAssemblyPublicKeys(
                ("Other", SigningTestHelpers.PublicKey2),
                ("Other", SigningTestHelpers.PublicKey),
                ("Another", default));

            var first = CreateCompilation(@"class A {}", references: new[] { MscorlibRef }, options: options);
            var second = CreateCompilation(@"class A {}", references: new[] { MscorlibRef }, options: TestOptions.DebugDll.WithFriendAccessibleAssemblyPublicKeys(
                ("Another", default),
                ("Other", SigningTestHelpers.PublicKey),
                ("Other", SigningTestHelpers.PublicKey2)));

            string[] firstValues = null;
            string[] secondValues = null;
            CompileAndVerify(first, verify: Verification.Skipped, symbolValidator: m => CaptureValues(m.ContainingAssembly, out firstValues));
            CompileAndVerify(second, verify: Verification.Skipped, symbolValidator: m => CaptureValues(m.ContainingAssembly, out secondValues));

            AssertEx.Equal(firstValues, secondValues);

            void CaptureValues(AssemblySymbol assembly, out string[] values)
            {
                values = assembly.GetAttributes("System.Runtime.CompilerServices", "IgnoresAccessChecksToAttribute")
                    .Select(a => (string)a.CommonConstructorArguments[0].Value)
                    .ToArray();
            }
        }

        private static void AssertNoIgnoresAccessChecksToAttribute(AssemblySymbol assembly)
        {
            AssertIgnoresAccessChecksToAttribute(assembly, includesAttributeDefinition: false, includesAttributeUse: false, publicDefinition: false);
        }

        private static void AssertIgnoresAccessChecksToAttribute(AssemblySymbol assembly)
        {
            AssertIgnoresAccessChecksToAttribute(assembly, includesAttributeDefinition: true, includesAttributeUse: true, publicDefinition: false);
        }

        private static void AssertIgnoresAccessChecksToAttribute(AssemblySymbol assembly, bool includesAttributeDefinition, bool includesAttributeUse, bool publicDefinition)
        {
            const string namespaceName = "System.Runtime.CompilerServices";
            const string typeName = "IgnoresAccessChecksToAttribute";
            const string attributeName = namespaceName + "." + typeName;
            var type = (NamedTypeSymbol)assembly.GlobalNamespace.GetMember(attributeName);
            var attribute = assembly.GetAttributes(namespaceName, typeName).FirstOrDefault();
            if (includesAttributeDefinition)
            {
                Assert.NotNull(type);
            }
            else
            {
                Assert.Null(type);
                if (includesAttributeUse)
                {
                    type = attribute.AttributeClass;
                }
            }
            if (type is object)
            {
                Assert.Equal(publicDefinition ? Accessibility.Public : Accessibility.Internal, type.DeclaredAccessibility);
            }
            if (includesAttributeUse)
            {
                Assert.Equal(type, attribute.AttributeClass);
            }
            else
            {
                Assert.Null(attribute);
            }
        }

    }
}
