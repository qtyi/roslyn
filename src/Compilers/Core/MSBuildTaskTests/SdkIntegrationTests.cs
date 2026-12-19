// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using Basic.CompilerLog.Util;
using Microsoft.Build.Logging.StructuredLogger;
using Microsoft.CodeAnalysis.Test.Utilities;
using Roslyn.Test.Utilities;
using Xunit;
using Xunit.Abstractions;

namespace Microsoft.CodeAnalysis.BuildTasks.UnitTests;

public sealed class SdkIntegrationTests : IDisposable
{
    public const string NetCoreTfm = "net10.0";

    public ITestOutputHelper TestOutputHelper { get; }
    public TempRoot Temp { get; }
    public TempDirectory ProjectDir { get; }
    public ArtifactUploadUtil ArtifactUploadUtil { get; }

    public SdkIntegrationTests(ITestOutputHelper testOutputHelper)
    {
        Assert.NotNull(DotNetSdkTestBase.DotNetInstallDir);
        TestOutputHelper = testOutputHelper;
        Temp = new TempRoot();
        ProjectDir = Temp.CreateDirectory();
        ArtifactUploadUtil = new ArtifactUploadUtil(testOutputHelper);
    }

    public void Dispose()
    {
        Temp.Dispose();
        ArtifactUploadUtil.Dispose();
    }

    public static string GetRoslynTargetsPath()
    {
        var p = typeof(SdkIntegrationTests).Assembly.Location!;
        var dir = Path.GetDirectoryName(p)!;
        var targets = Path.Combine(dir, "Microsoft.CSharp.Core.targets");
        Assert.True(File.Exists(targets));
        return dir;
    }

    /// <summary>
    /// Runs the build and returns the path to the binary log file
    /// </summary>
    private string RunBuild(
        string projectFilePath,
        string? additionalArguments = null,
        IEnumerable<KeyValuePair<string, string>>? additionalEnvironmentVars = null,
        bool succeeds = true)
    {
        var workingDirectory = Path.GetDirectoryName(projectFilePath)!;
        ArtifactUploadUtil.AddDirectory(workingDirectory);

        var args = new StringBuilder();
        args.Append("build /bl ");
        args.Append($"/p:RoslynTargetsPath={GetRoslynTargetsPath()} ");
        args.Append($"/p:RoslynTasksAssembly={typeof(Csc).Assembly.Location} ");
        args.Append($"/p:RoslynCompilerType=Custom ");
        if (additionalArguments is not null)
        {
            args.Append(additionalArguments);
        }

        var result = ProcessUtilities.Run(DotNetSdkTestBase.DotNetExeName, args.ToString(), workingDirectory, additionalEnvironmentVars);
        if (succeeds)
        {
            Assert.True(result.ExitCode == 0, $"MSBuild failed with exit code {result.ExitCode}: {result.Output}");
        }
        else
        {
            Assert.False(result.ExitCode == 0, $"MSBuild failed with exit code {result.ExitCode}: {result.Output}");
        }

        return Path.Combine(workingDirectory, "msbuild.binlog");
    }

    private static List<Compilation> ReadCompilations(string binaryLogPath)
    {
        using var reader = BinaryLogReader.Create(binaryLogPath, BasicAnalyzerKind.None);
        var list = new List<Compilation>();
        foreach (var compilerCall in reader.ReadAllCompilerCalls())
        {
            var compilation = reader.ReadCompilationData(compilerCall).GetCompilationAfterGenerators();
            list.Add(compilation);
        }

        return list;
    }

    [ConditionalFact(typeof(DotNetSdkAvailable))]
    public void Console()
    {
        var projectFile = ProjectDir.CreateFile("console.csproj");
        projectFile.WriteAllText($"""
            <Project Sdk="Microsoft.NET.Sdk">

              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>{NetCoreTfm}</TargetFramework>
                <ImplicitUsings>enable</ImplicitUsings>
                <Nullable>enable</Nullable>
              </PropertyGroup>
            </Project>
            """);

        ProjectDir.CreateFile("hello.cs").WriteAllText("""
            Console.WriteLine("Hello, World!");
            """);

        var binlogPath = RunBuild(projectFile.Path);
        var compilations = ReadCompilations(binlogPath);
        Assert.Single(compilations);
        Assert.True(compilations[0].SyntaxTrees.Any(x => Path.GetFileName(x.FilePath) == "hello.cs"));
        ArtifactUploadUtil.SetSucceeded();
    }

    [ConditionalTheory(typeof(DotNetSdkAvailable))]
    [InlineData(NetCoreTfm, true)]
    [InlineData("net6.0", true)]
    [InlineData("netstandard2.0", false)]
    [InlineData("net472", false)]
    public void StrongNameWarningCSharp(string tfm, bool expectStrongNameSuppression)
    {
        var projectFile = ProjectDir.CreateFile("console.csproj");
        projectFile.WriteAllText($"""
            <Project Sdk="Microsoft.NET.Sdk">

              <PropertyGroup>
                <OutputType>Library</OutputType>
                <TargetFramework>{tfm}</TargetFramework>
              </PropertyGroup>
            </Project>
            """);

        ProjectDir.CreateFile("hello.cs").WriteAllText("""
            class C { }
            """);

        var binlogPath = RunBuild(projectFile.Path);
        var compilation = ReadCompilations(binlogPath).Single();
        var options = compilation.Options;
        if (expectStrongNameSuppression)
        {
            Assert.True(options.SpecificDiagnosticOptions.TryGetValue("CS8002", out ReportDiagnostic d));
            Assert.Equal(ReportDiagnostic.Suppress, d);
        }
        else
        {
            Assert.False(options.SpecificDiagnosticOptions.TryGetValue("CS8002", out _));
        }

        ArtifactUploadUtil.SetSucceeded();
    }

    [ConditionalTheory(typeof(DotNetSdkAvailable))]
    [InlineData(NetCoreTfm, true)]
    [InlineData("net6.0", true)]
    [InlineData("netstandard2.0", false)]
    [InlineData("net472", false)]
    public void StrongNameWarningVisualBasic(string tfm, bool expectStrongNameSuppression)
    {
        var projectFile = ProjectDir.CreateFile("console.vbproj");
        projectFile.WriteAllText($"""
            <Project Sdk="Microsoft.NET.Sdk">

              <PropertyGroup>
                <OutputType>Library</OutputType>
                <TargetFramework>{tfm}</TargetFramework>
              </PropertyGroup>
            </Project>
            """);

        ProjectDir.CreateFile("hello.vb").WriteAllText("""
            Module M
            End Module
            """);

        var binlogPath = RunBuild(projectFile.Path);
        var compilation = ReadCompilations(binlogPath).Single();
        var options = compilation.Options;
        if (expectStrongNameSuppression)
        {
            Assert.True(options.SpecificDiagnosticOptions.TryGetValue("BC41997", out ReportDiagnostic d));
            Assert.Equal(ReportDiagnostic.Suppress, d);
        }
        else
        {
            Assert.False(options.SpecificDiagnosticOptions.TryGetValue("BC41997", out _));
        }

        ArtifactUploadUtil.SetSucceeded();
    }

    [ConditionalFact(typeof(DotNetSdkAvailable))]
    [WorkItem("https://github.com/dotnet/roslyn/issues/82721")]
    public void EditorConfig_EmbeddedInBinlog_Generated()
    {
        var projectFile = ProjectDir.CreateFile("console.csproj");
        projectFile.WriteAllText($"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>{NetCoreTfm}</TargetFramework>
              </PropertyGroup>

              <ItemGroup>
                <CompilerVisibleProperty Include="RootNamespace" />
              </ItemGroup>
            </Project>
            """);

        ProjectDir.CreateFile("c.cs").WriteAllText("""
            class C { }
            """);

        var binlogPath = RunBuild(projectFile.Path);

        var build = BinaryLog.ReadBuild(binlogPath);

        string embeddedText = build.SourceFiles
            .Single(static f => f.FullPath.EndsWith("GeneratedMSBuildEditorConfig.editorconfig", StringComparison.OrdinalIgnoreCase))
            .Text;

        Assert.Contains("is_global = true", embeddedText);
        Assert.Contains("build_property.RootNamespace", embeddedText);
        ArtifactUploadUtil.SetSucceeded();
    }

    [ConditionalFact(typeof(DotNetSdkAvailable))]
    [WorkItem("https://github.com/dotnet/roslyn/issues/82721")]
    public void EditorConfig_EmbeddedInBinlog_FromTarget()
    {
        string analyzerGlobalConfigText = """
            is_global = true
            some_prop = some_val
            """;
        var analyzerGlobalConfig = ProjectDir.CreateFile("analyzer.globalconfig").WriteAllText(analyzerGlobalConfigText);

        var projectFile = ProjectDir.CreateFile("console.csproj");
        projectFile.WriteAllText($"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>{NetCoreTfm}</TargetFramework>
              </PropertyGroup>

              <Target Name="AddAnalyzerPackageEditorConfigFile" BeforeTargets="CoreCompile">
                <ItemGroup>
                  <EditorConfigFiles Include="{analyzerGlobalConfig.Path}" />
                </ItemGroup>
              </Target>
            </Project>
            """);

        ProjectDir.CreateFile("c.cs").WriteAllText("""
            class C { }
            """);

        var binlogPath = RunBuild(projectFile.Path);

        var build = BinaryLog.ReadBuild(binlogPath);

        string embeddedText = build.SourceFiles
            .Single(f => f.FullPath.Equals(analyzerGlobalConfig.Path, StringComparison.OrdinalIgnoreCase))
            .Text;

        Assert.Equal(analyzerGlobalConfigText, embeddedText);
        ArtifactUploadUtil.SetSucceeded();
    }

    // Public key for Roslyn's SymbolsTests.snKey.snk test key, used to verify
    // that the PublicKey form of an InternalsVisibleFrom item survives the MSBuild wiring.
    private const string TestPublicKey = "00240000048000009400000006020000002400005253413100040000010001002b986f6b5ea5717d35c72d38561f413e267029efa9b5f107b9331d83df657381325b3a67b75812f63a9436ceccb49494de8f574f8e639d4d26c0fcf8b0e9a1a196b80b6f6ed053628d10d027e032df2ed1d60835e5f47d32c9ef6da10d0366a319573362c821b5f8fa5abc5bb22241de6f666a85d82d6ba8c3090d01636bd2bb";

    [ConditionalFact(typeof(DotNetSdkAvailable))]
    public void InternalsVisibleFrom_CSharp()
    {
        var giverDir = ProjectDir.CreateDirectory("Giver");
        giverDir.CreateFile("Giver.csproj").WriteAllText($"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>{NetCoreTfm}</TargetFramework>
                <AssemblyName>Giver</AssemblyName>
              </PropertyGroup>
            </Project>
            """);
        giverDir.CreateFile("Api.cs").WriteAllText("""
            namespace Giver;

            public static class Api
            {
                internal static string InternalValue() => "internal-giver";
            }
            """);

        var requestorDir = ProjectDir.CreateDirectory("Requestor");
        var projectFile = requestorDir.CreateFile("Requestor.csproj");
        projectFile.WriteAllText($"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>{NetCoreTfm}</TargetFramework>
                <AssemblyName>Requestor</AssemblyName>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="../Giver/Giver.csproj" />
                <InternalsVisibleFrom Include="Giver" />
                <InternalsVisibleFrom Include="Other, PublicKey={TestPublicKey}" />
              </ItemGroup>
            </Project>
            """);
        requestorDir.CreateFile("Consumer.cs").WriteAllText("""
            namespace Requestor;

            public static class Consumer
            {
                public static string Read() => Giver.Api.InternalValue();
            }
            """);

        // Without the InternalsVisibleFrom item the internal member cannot be bound.
        RunBuild(projectFile.Path);

        var outputPath = Path.Combine(requestorDir.Path, "bin", "Debug", NetCoreTfm, "Requestor.dll");
        Assert.True(File.Exists(outputPath), $"Expected assembly '{outputPath}' was not produced.");
        var values = ReadIgnoresAccessChecksTo(outputPath);
        Assert.Equal(2, values.Count);
        Assert.Contains("Giver", values);
        Assert.Contains($"Other, PublicKey={TestPublicKey}", values);
        ArtifactUploadUtil.SetSucceeded();
    }

    [ConditionalFact(typeof(DotNetSdkAvailable))]
    public void InternalsVisibleFrom_VisualBasic()
    {
        var giverDir = ProjectDir.CreateDirectory("Giver");
        giverDir.CreateFile("Giver.csproj").WriteAllText($"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>{NetCoreTfm}</TargetFramework>
                <AssemblyName>Giver</AssemblyName>
              </PropertyGroup>
            </Project>
            """);
        giverDir.CreateFile("Api.cs").WriteAllText("""
            namespace Giver;

            public static class Api
            {
                internal static string InternalValue() => "internal-giver";
            }
            """);

        var requestorDir = ProjectDir.CreateDirectory("VBRequestor");
        var projectFile = requestorDir.CreateFile("VBRequestor.vbproj");
        projectFile.WriteAllText($"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>{NetCoreTfm}</TargetFramework>
                <AssemblyName>VBRequestor</AssemblyName>
                <RootNamespace></RootNamespace>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="../Giver/Giver.csproj" />
                <InternalsVisibleFrom Include="Giver" />
              </ItemGroup>
            </Project>
            """);
        requestorDir.CreateFile("Consumer.vb").WriteAllText("""
            Public Module Consumer
                Public Function Read() As String
                    Return Giver.Api.InternalValue()
                End Function
            End Module
            """);

        // Without the InternalsVisibleFrom item the internal member cannot be bound.
        RunBuild(projectFile.Path);

        var outputPath = Path.Combine(requestorDir.Path, "bin", "Debug", NetCoreTfm, "VBRequestor.dll");
        Assert.True(File.Exists(outputPath), $"Expected assembly '{outputPath}' was not produced.");
        var values = ReadIgnoresAccessChecksTo(outputPath);
        Assert.Single(values);
        Assert.Equal("Giver", values[0]);
        ArtifactUploadUtil.SetSucceeded();
    }

    private static List<string> ReadIgnoresAccessChecksTo(string assemblyPath)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var peReader = new PEReader(stream);
        var metadataReader = peReader.GetMetadataReader();
        var values = new List<string>();

        foreach (var customAttributeHandle in metadataReader.CustomAttributes)
        {
            var customAttribute = metadataReader.GetCustomAttribute(customAttributeHandle);
            string? typeName = null;
            switch (customAttribute.Constructor.Kind)
            {
                case HandleKind.MethodDefinition:
                    var methodDefinition = metadataReader.GetMethodDefinition((MethodDefinitionHandle)customAttribute.Constructor);
                    var declaringType = metadataReader.GetTypeDefinition(methodDefinition.GetDeclaringType());
                    typeName = metadataReader.GetString(declaringType.Namespace) + "." + metadataReader.GetString(declaringType.Name);
                    break;

                case HandleKind.MemberReference:
                    var memberReference = metadataReader.GetMemberReference((MemberReferenceHandle)customAttribute.Constructor);
                    if (memberReference.Parent.Kind == HandleKind.TypeReference)
                    {
                        var typeReference = metadataReader.GetTypeReference((TypeReferenceHandle)memberReference.Parent);
                        typeName = metadataReader.GetString(typeReference.Namespace) + "." + metadataReader.GetString(typeReference.Name);
                    }
                    else if (memberReference.Parent.Kind == HandleKind.TypeDefinition)
                    {
                        var typeDefinition = metadataReader.GetTypeDefinition((TypeDefinitionHandle)memberReference.Parent);
                        typeName = metadataReader.GetString(typeDefinition.Namespace) + "." + metadataReader.GetString(typeDefinition.Name);
                    }
                    break;
            }

            if (typeName != "System.Runtime.CompilerServices.IgnoresAccessChecksToAttribute")
            {
                continue;
            }

            var blobReader = metadataReader.GetBlobReader(customAttribute.Value);
            Assert.Equal(1, (int)blobReader.ReadUInt16());
            values.Add(blobReader.ReadSerializedString()!);
        }

        return values;
    }
}
