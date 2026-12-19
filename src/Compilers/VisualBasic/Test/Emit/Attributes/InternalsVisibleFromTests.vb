' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Linq
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Microsoft.CodeAnalysis.VisualBasic.UnitTests
Imports Roslyn.Test.Utilities
Imports Xunit

Partial Public Class InternalsVisibleToAndStrongNameTests

    Private Shared Function WithFriendAccessibleAssemblies(
        options As VisualBasicCompilationOptions,
        name As String,
        publicKey As ImmutableArray(Of Byte)) As VisualBasicCompilationOptions

        Dim keys = ImmutableHashSet(Of ImmutableArray(Of Byte)).Empty.Add(publicKey)
        Return options.WithFriendAccessibleAssemblyPublicKeys(
            {New KeyValuePair(Of String, ImmutableHashSet(Of ImmutableArray(Of Byte)))(name, keys)})
    End Function

    <Theory>
    <MemberData(NameOf(AllProviderParseOptions))>
    Public Sub IVFBasicCompilation(parseOptions As VisualBasicParseOptions)
        Dim giver = CreateCompilation(
"
Public Class C
    Friend Sub Goo()
    End Sub
End Class",
            assemblyName:="Giver",
            options:=TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile),
            parseOptions:=parseOptions)

        giver.VerifyDiagnostics()

        Dim consumerSource = "
Public Class A
    Friend Class B
        Protected Sub New(o As C)
            o.Goo()
        End Sub
    End Class
End Class"

        Dim consumer = CreateCompilation(
            consumerSource,
            references:={New VisualBasicCompilationReference(giver)},
            assemblyName:="Consumer",
            options:=WithFriendAccessibleAssemblies(
                TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile), "Giver", s_publicKey),
            parseOptions:=parseOptions)

        consumer.VerifyDiagnostics()
        Assert.True(DirectCast(giver.Assembly, IAssemblySymbol).GivesAccessTo(DirectCast(consumer.Assembly, IAssemblySymbol)))

        Dim consumerWithoutFriend = CreateCompilation(
            consumerSource,
            references:={New VisualBasicCompilationReference(giver)},
            assemblyName:="ConsumerWithoutFriend",
            options:=TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile),
            parseOptions:=parseOptions)

        Assert.NotEmpty(consumerWithoutFriend.GetDiagnostics())
    End Sub

    <Theory>
    <MemberData(NameOf(AllProviderParseOptions))>
    Public Sub IVFBasicMetadata(parseOptions As VisualBasicParseOptions)
        Dim giver = CreateCompilation(
"
Public Class C
    Friend Sub Goo()
    End Sub
End Class",
            assemblyName:="Giver",
            options:=TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile),
            parseOptions:=parseOptions)

        giver.VerifyDiagnostics()
        Dim giverReference = giver.EmitToImageReference()

        Dim consumerSource = "
Public Class A
    Friend Class B
        Protected Sub New(o As C)
            o.Goo()
        End Sub
    End Class
End Class"

        Dim consumer = CreateCompilation(
            consumerSource,
            references:={giverReference},
            assemblyName:="Consumer",
            options:=WithFriendAccessibleAssemblies(
                TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile), "Giver", s_publicKey),
            parseOptions:=parseOptions)

        consumer.VerifyDiagnostics()

        Dim consumerWithoutFriend = CreateCompilation(
            consumerSource,
            references:={giverReference},
            assemblyName:="ConsumerWithoutFriend",
            options:=TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile),
            parseOptions:=parseOptions)

        Assert.NotEmpty(consumerWithoutFriend.GetDiagnostics())
    End Sub

    <Fact>
    Public Sub IVFGivesAccessToUsingDifferentKeys()
        Dim giver = CreateCompilation(
"Public Class C
End Class",
            assemblyName:="Giver",
            options:=TestOptions.SigningReleaseDll.WithCryptoKeyFile(SigningTestHelpers.KeyPairFile2))

        giver.VerifyDiagnostics()

        Dim consumer = CreateCompilation(
"Public Class A
End Class",
            references:={New VisualBasicCompilationReference(giver)},
            assemblyName:="Consumer",
            options:=WithFriendAccessibleAssemblies(
                TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile), "Giver", s_publicKey2))

        consumer.VerifyDiagnostics()
        Assert.True(DirectCast(giver.Assembly, IAssemblySymbol).GivesAccessTo(DirectCast(consumer.Assembly, IAssemblySymbol)))
    End Sub

    ' VB intentionally keeps its pre-existing, stricter internals-visible-to semantics: only
    ' IVTConclusion.Match grants access, while C# also accepts IVTConclusion.OneSignedOneNot.
    ' This test documents that the same rule applies to friend access declared via
    ' FriendAccessibleAssemblyPublicKeys (InternalsVisibleFrom).
    <Fact>
    Public Sub IVFNotBothSigned_VBStoVB()
        Dim giver = CreateCompilation(
"
Public Class C
    Friend Sub Goo()
    End Sub
End Class",
            assemblyName:="Paul",
            options:=TestOptions.SigningReleaseDll)

        giver.VerifyDiagnostics()

        Dim consumerSource = "
Public Class A
    Friend Class B
        Protected Sub New(o As C)
            o.Goo()
        End Sub
    End Class
End Class"

        Dim consumer = CreateCompilation(
            consumerSource,
            references:={New VisualBasicCompilationReference(giver)},
            assemblyName:="John",
            options:=WithFriendAccessibleAssemblies(
                TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile), "Paul", ImmutableArray(Of Byte).Empty))

        Assert.False(DirectCast(giver.Assembly, IAssemblySymbol).GivesAccessTo(DirectCast(consumer.Assembly, IAssemblySymbol)))
        ' C# accepts IVTConclusion.OneSignedOneNot here and allows access. VB only accepts
        ' IVTConclusion.Match, so the strong-named consumer cannot access the Friend member
        ' of the weak-named giver even though InternalsVisibleFrom was declared.
        consumer.VerifyDiagnostics(
            Diagnostic(ERRID.ERR_InaccessibleMember3, "o.Goo").
                WithArguments("C", "Friend Sub Goo()", "Friend").
                WithLocation(5, 13))
    End Sub

    <Fact>
    Public Sub IVFKeyMismatch_GivesAccessToReturnsFalse()
        Dim giver = CreateCompilation(
"Public Class C
End Class",
            assemblyName:="Giver",
            options:=TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile))

        giver.VerifyDiagnostics()

        Dim consumer = CreateCompilation(
"Public Class A
End Class",
            references:={New VisualBasicCompilationReference(giver)},
            assemblyName:="Consumer",
            options:=WithFriendAccessibleAssemblies(
                TestOptions.SigningReleaseDll.WithCryptoKeyFile(s_keyPairFile), "Giver", s_publicKey2))

        Assert.False(DirectCast(giver.Assembly, IAssemblySymbol).GivesAccessTo(DirectCast(consumer.Assembly, IAssemblySymbol)))
    End Sub

    <Fact>
    Public Sub IVFDeferredFailKeyMismatch_AssemblyKeyFile()
        Dim giver = CreateCompilation(
"
Friend Class AssemblyKeyFileAttribute
    Inherits System.Attribute

    Public Sub New()
    End Sub
End Class",
            assemblyName:="Giver",
            options:=TestOptions.SigningReleaseDll.WithCryptoKeyFile(SigningTestHelpers.KeyPairFile2))

        giver.VerifyDiagnostics()

        Dim requestorSource = "<Assembly: AssemblyKeyFile()>" & vbCrLf &
                              "<Assembly: System.Reflection.AssemblyKeyFile(""" & s_keyPairFile & """)>" & vbCrLf &
                              "Public Class A" & vbCrLf &
                              "End Class"

        Dim requestor = CreateCompilation(
            requestorSource,
            references:={New VisualBasicCompilationReference(giver)},
            assemblyName:="Requestor",
            options:=WithFriendAccessibleAssemblies(TestOptions.SigningReleaseDll, "Giver", s_publicKey))

        Assert.False(DirectCast(giver.Assembly, IAssemblySymbol).GivesAccessTo(DirectCast(requestor.Assembly, IAssemblySymbol)))
        requestor.VerifyDiagnostics(
            Diagnostic(ERRID.ERR_FriendRefNotEqualToOrigin).
                WithArguments(requestor.Assembly.Identity.ToString(), giver.Assembly.Identity.ToString()).
                WithLocation(1, 1))
    End Sub

    <Fact>
    Public Sub IgnoresAccessChecksToAttribute_IsEmitted()
        Dim comp = CreateCompilation(
"Public Class C
End Class",
            options:=WithFriendAccessibleAssemblies(TestOptions.DebugDll, "Other", s_publicKey))

        comp.VerifyDiagnostics()
        CompileAndVerify(comp, symbolValidator:=Sub(m)
                                                    Dim assembly = m.ContainingAssembly

                                                    Dim attributeType = assembly.GetTypeByMetadataName("System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute")
                                                    Assert.NotNull(attributeType)
                                                    Assert.Equal(Accessibility.Friend, attributeType.DeclaredAccessibility)

                                                    Dim attributes = assembly.GetAttributes().
                                                        Where(Function(a) a.AttributeClass.ToDisplayString() = "System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute").
                                                        ToArray()
                                                    Assert.Equal(1, attributes.Length)
                                                    Assert.Equal("Other, PublicKey=" & AssemblyIdentity.PublicKeyToString(s_publicKey), CStr(attributes(0).CommonConstructorArguments(0).Value))
                                                End Sub)
    End Sub

End Class
