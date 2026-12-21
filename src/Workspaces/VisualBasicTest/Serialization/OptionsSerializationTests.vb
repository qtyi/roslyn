' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Linq
Imports System.Threading
Imports Microsoft.CodeAnalysis.Collections
Imports Microsoft.CodeAnalysis.Serialization
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Roslyn.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests.Serialization
    <UseExportProvider>
    Public NotInheritable Class OptionsSerializationTests
        Private Shared ReadOnly s_publicKey1 As ImmutableArray(Of Byte) = ImmutableArray.Create(Of Byte)(CByte(0), CByte(1), CByte(&H7F), CByte(&H80), CByte(&HFE), CByte(&HFF))
        Private Shared ReadOnly s_publicKey2 As ImmutableArray(Of Byte) = ImmutableArray.Create(Of Byte)(CByte(&H10), CByte(&H20), CByte(&H30))

        <Fact, WorkItem(2325692, "https://devdiv.visualstudio.com/DevDiv/_workitems/edit/2325692")>
        Public Sub TestNullGlobalImport()
            Dim options = New VisualBasicCompilationOptions(
                OutputKind.ConsoleApplication,
                "module",
                globalImports:={Nothing})

            Using workspace = New AdhocWorkspace()
                Dim service = workspace.Services.GetLanguageServices(LanguageNames.VisualBasic).GetService(Of IOptionsSerializationService)()

                Using stream = New MemoryStream()
                    Dim writer = New ObjectWriter(stream, leaveOpen:=True)
                    service.WriteTo(options, writer, CancellationToken.None)
                    stream.Position = 0

                    Dim reader = ObjectReader.TryGetReader(stream, leaveOpen:=True)
                    Dim serializedOptions = DirectCast(
                        service.ReadCompilationOptionsFrom(reader, CancellationToken.None),
                        VisualBasicCompilationOptions)

                    Assert.Empty(serializedOptions.GlobalImports)
                End Using
            End Using
        End Sub

        <Fact>
        Public Sub FriendAccessibleAssemblyPublicKeysRoundTrip()
            Dim options = New VisualBasicCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                rootNamespace:="Test.Root",
                optionStrict:=OptionStrict.On,
                optionInfer:=False,
                optionExplicit:=False,
                optionCompareText:=True,
                friendAccessibleAssemblyPublicKeys:=
                {
                    New KeyValuePair(Of String, ImmutableHashSet(Of ImmutableArray(Of Byte)))(
                        "Giver2",
                        ImmutableHashSet.Create(Of ImmutableArray(Of Byte))(s_publicKey2, ImmutableArray(Of Byte).Empty)),
                    New KeyValuePair(Of String, ImmutableHashSet(Of ImmutableArray(Of Byte)))(
                        "Giver1",
                        ImmutableHashSet.Create(Of ImmutableArray(Of Byte))(s_publicKey1, s_publicKey2)),
                    New KeyValuePair(Of String, ImmutableHashSet(Of ImmutableArray(Of Byte)))(
                        "NoKey",
                        ImmutableHashSet(Of ImmutableArray(Of Byte)).Empty)
                })

            Dim serializedOptions = RoundTrip(options)

            AssertFriendAccessibleAssemblyPublicKeysEqual(options, serializedOptions)
            Assert.Equal("Test.Root", serializedOptions.RootNamespace)
            Assert.Equal(OptionStrict.On, serializedOptions.OptionStrict)
            Assert.False(serializedOptions.OptionInfer)
            Assert.False(serializedOptions.OptionExplicit)
            Assert.True(serializedOptions.OptionCompareText)
        End Sub

        <Fact>
        Public Sub FriendAccessibleAssemblyPublicKeysRoundTrip_Empty()
            Dim options = New VisualBasicCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                rootNamespace:="Test.Root",
                optionStrict:=OptionStrict.On,
                optionInfer:=False,
                optionExplicit:=False,
                optionCompareText:=True)
            Assert.Empty(options.FriendAccessibleAssemblyPublicKeys)

            Dim serializedOptions = RoundTrip(options)

            Assert.Empty(serializedOptions.FriendAccessibleAssemblyPublicKeys)
            Assert.Equal("Test.Root", serializedOptions.RootNamespace)
            Assert.Equal(OptionStrict.On, serializedOptions.OptionStrict)
            Assert.False(serializedOptions.OptionInfer)
            Assert.False(serializedOptions.OptionExplicit)
            Assert.True(serializedOptions.OptionCompareText)
        End Sub

        <Fact>
        Public Sub FriendAccessibleAssemblyPublicKeysSerializationIsOrderIndependent()
            Dim first = New VisualBasicCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                friendAccessibleAssemblyPublicKeys:=
                {
                    New KeyValuePair(Of String, ImmutableHashSet(Of ImmutableArray(Of Byte)))(
                        "Giver2",
                        ImmutableHashSet.Create(Of ImmutableArray(Of Byte))(s_publicKey2, ImmutableArray(Of Byte).Empty)),
                    New KeyValuePair(Of String, ImmutableHashSet(Of ImmutableArray(Of Byte)))(
                        "Giver1",
                        ImmutableHashSet.Create(Of ImmutableArray(Of Byte))(s_publicKey1, s_publicKey2))
                })
            Dim second = New VisualBasicCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                friendAccessibleAssemblyPublicKeys:=
                {
                    New KeyValuePair(Of String, ImmutableHashSet(Of ImmutableArray(Of Byte)))(
                        "Giver1",
                        ImmutableHashSet.Create(Of ImmutableArray(Of Byte))(s_publicKey2, s_publicKey1)),
                    New KeyValuePair(Of String, ImmutableHashSet(Of ImmutableArray(Of Byte)))(
                        "Giver2",
                        ImmutableHashSet.Create(Of ImmutableArray(Of Byte))(ImmutableArray(Of Byte).Empty, s_publicKey2))
                })

            Assert.True(Serialize(first).SequenceEqual(Serialize(second)))
            AssertFriendAccessibleAssemblyPublicKeysEqual(first, RoundTrip(first))
            AssertFriendAccessibleAssemblyPublicKeysEqual(second, RoundTrip(second))
        End Sub

        Private Shared Function Serialize(options As VisualBasicCompilationOptions) As Byte()
            Using workspace = New AdhocWorkspace()
                Dim service = workspace.Services.GetLanguageServices(LanguageNames.VisualBasic).GetService(Of IOptionsSerializationService)()

                Using stream = New MemoryStream()
                    Dim writer = New ObjectWriter(stream, leaveOpen:=True)
                    service.WriteTo(options, writer, CancellationToken.None)
                    Return stream.ToArray()
                End Using
            End Using
        End Function

        Private Shared Function RoundTrip(options As VisualBasicCompilationOptions) As VisualBasicCompilationOptions
            Using workspace = New AdhocWorkspace()
                Dim service = workspace.Services.GetLanguageServices(LanguageNames.VisualBasic).GetService(Of IOptionsSerializationService)()

                Using stream = New MemoryStream(Serialize(options))
                    Dim reader = ObjectReader.TryGetReader(stream, leaveOpen:=True)
                    Return DirectCast(service.ReadCompilationOptionsFrom(reader, CancellationToken.None), VisualBasicCompilationOptions)
                End Using
            End Using
        End Function

        Private Shared Sub AssertFriendAccessibleAssemblyPublicKeysEqual(
            expected As VisualBasicCompilationOptions,
            actual As VisualBasicCompilationOptions)
            Dim expectedMap = expected.FriendAccessibleAssemblyPublicKeys
            Dim actualMap = actual.FriendAccessibleAssemblyPublicKeys
            Assert.Equal(expectedMap.Count, actualMap.Count)

            For Each pair In expectedMap
                Dim actualKeys As ImmutableHashSet(Of ImmutableArray(Of Byte)) = Nothing
                Assert.True(actualMap.TryGetValue(pair.Key.ToUpperInvariant(), actualKeys), $"Missing assembly '{pair.Key}'.")
                Assert.Equal(pair.Value.Count, actualKeys.Count)
                For Each expectedKey In pair.Value
                    Assert.True(actualKeys.Any(Function(actualKey) actualKey.SequenceEqual(expectedKey)))
                Next
            Next
        End Sub
    End Class
End Namespace
