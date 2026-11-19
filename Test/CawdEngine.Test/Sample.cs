namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Collections.Immutable;
using System.IO;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

internal static class Sample
{
    public const string ProjectFilePath = @"C:\Project\Project.csproj";
    public const string OtherProjectFilePath = @"C:\Other\Other.csproj";
    public const string AssemblyName = "Project";
    public const string OtherAssemblyName = "Other";
    public const string SourceFilePath = @"C:\Project\Account.cs";
    public const string OtherSourceFilePath = @"C:\Other\Library.cs";
    public const long CompilationId = 0x0123456789ABCDEF;

    public const string VerifiedSource = """
        namespace My;

        public class Account
        {
            /// <postcondition condition="result == amount"/>
            /// <nothrow/>
            public int Deposit(int amount) { return amount; }
        }
        """;

    public const string FailingSource = """
        namespace My;

        public class Account
        {
            /// <postcondition condition="result &gt; amount"/>
            /// <nothrow/>
            public int Deposit(int amount) { return amount; }
        }
        """;

    public static string CoreLibraryPath { get; } = typeof(object).Assembly.Location;

    public static T CreateNull<T>()
        where T : class
        => null!;

    public static ProjectData CreateProject(string source, string projectFilePath = ProjectFilePath, string assemblyName = AssemblyName, string sourceFilePath = SourceFilePath)
        => new()
        {
            ProjectFilePath = projectFilePath,
            AssemblyName = assemblyName,
            SourceFiles = [new SourceFile { FilePath = sourceFilePath, Text = source }],
            MetadataReferences = [new MetadataReferenceData { FilePath = CoreLibraryPath }],
            ParseOptions = new ParseOptionsData { LanguageVersion = LanguageVersion.Latest, DocumentationMode = DocumentationMode.Parse },
            CompilationOptions = new CompilationOptionsData { OutputKind = OutputKind.DynamicallyLinkedLibrary, NullableContextOptions = NullableContextOptions.Enable },
        };

    public static CodeBase CreateCodeBase(string source, params ImmutableArray<string> symbolIds)
        => new()
        {
            Projects = [CreateProject(source)],
            SymbolIds = symbolIds,
        };

    public static CodeBase CreateCodeBase(params ImmutableArray<ProjectData> projects)
        => new() { Projects = projects };

    public static string CreateWorkingDirectory()
    {
        string WorkingDirectory = Path.Combine(Path.GetTempPath(), "CawdEngine.Test", Guid.NewGuid().ToString("N"));

        _ = Directory.CreateDirectory(WorkingDirectory);
        return WorkingDirectory;
    }

    public static void DeleteWorkingDirectory(string workingDirectory)
    {
        if (Directory.Exists(workingDirectory))
            Directory.Delete(workingDirectory, recursive: true);
    }

    public static void NoHeartbeat()
    {
    }
}
