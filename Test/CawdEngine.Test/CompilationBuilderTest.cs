namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

[TestFixture]
internal class CompilationBuilderTest
{
    private const string LibrarySource = "namespace Lib; public class Shape { }";
    private const string ApplicationSource = "namespace App; public class Square : Lib.Shape { }";

    private string WorkingDirectory = string.Empty;

    [SetUp]
    public void SetUp()
        => WorkingDirectory = Sample.CreateWorkingDirectory();

    [TearDown]
    public void TearDown()
        => Sample.DeleteWorkingDirectory(WorkingDirectory);

    [Test]
    public void TestNoProject()
    {
        bool IsBuilt = Build(CodeBase.Empty, out _, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.False);
        Assert.That(Message, Is.EqualTo("The code base contains no project."));
    }

    [Test]
    public void TestProjectReference()
    {
        CodeBase CodeBase = CreateReferencingCodeBase(0, ["Alias"]);

        bool IsBuilt = Build(CodeBase, out ImmutableArray<Compilation> Compilations, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.True, Message);
        Assert.That(Message, Is.Empty);
        Assert.That(Compilations.Select(p => p.AssemblyName), Is.EqualTo([Sample.AssemblyName, Sample.OtherAssemblyName]), "The compilations are in the order of the projects.");
        Assert.That(Compilations[0].References.OfType<CompilationReference>().Single().Properties.Aliases, Is.EqualTo(["Alias"]));
    }

    [Test]
    public void TestCycle()
    {
        CodeBase CodeBase = Sample.CreateCodeBase(Sample.CreateProject(LibrarySource) with { ProjectReferences = [new ProjectReferenceData { ProjectIndex = 0 }] });

        bool IsBuilt = Build(CodeBase, out ImmutableArray<Compilation> Compilations, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.False);
        Assert.That(Compilations, Is.Empty);
        Assert.That(Message, Is.EqualTo($"The project {Sample.ProjectFilePath} references itself."));
    }

    [Test]
    public void TestBuildOrder()
    {
        ImmutableArray<ProjectData> Projects =
        [
            CreateProject(0, [1, 2]),
            CreateProject(1, [2]),
            CreateProject(2, []),
        ];

        bool IsOrdered = CompilationBuilder.TryGetBuildOrder(Projects, out ImmutableArray<int> BuildOrder, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsOrdered, Is.True);
        Assert.That(BuildOrder, Is.EqualTo([2, 1, 0]));
        Assert.That(Message, Is.Empty);
    }

    [Test]
    public void TestBuildOrderCycle()
    {
        const string Path1 = @"C:\P1.csproj";

        ImmutableArray<ProjectData> Projects =
        [
            CreateProject(0, []),
            CreateProject(1, [2]),
            CreateProject(2, [1]),
        ];

        bool IsOrdered = CompilationBuilder.TryGetBuildOrder(Projects, out ImmutableArray<int> BuildOrder, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsOrdered, Is.False);
        Assert.That(BuildOrder, Is.Empty);
        Assert.That(Message, Is.EqualTo($"The project references form a cycle that includes the project {Path1}."));
    }

    [Test]
    public void TestBuildOrderWithoutProject()
    {
        bool IsOrdered = CompilationBuilder.TryGetBuildOrder([], out ImmutableArray<int> BuildOrder, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsOrdered, Is.True);
        Assert.That(BuildOrder, Is.Empty);
        Assert.That(Message, Is.Empty);
    }

    [Test]
    public void TestInvalidReferences()
    {
        const string Path0 = @"C:\P0.csproj";

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(GetOrderMessage([CreateProject(0, [5])]), Is.EqualTo($"The project {Path0} references the project at index 5, which doesn't exist."));
        Assert.That(GetOrderMessage([CreateProject(0, [1])]), Is.EqualTo($"The project {Path0} references the project at index 1, which doesn't exist."));
        Assert.That(GetOrderMessage([CreateProject(0, [-1])]), Is.EqualTo($"The project {Path0} references the project at index -1, which doesn't exist."));
        Assert.That(GetOrderMessage([CreateProject(0, [0])]), Is.EqualTo($"The project {Path0} references itself."));
        Assert.That(GetOrderMessage([CreateProject(0, [1]), CreateProject(1, [0])]), Is.EqualTo($"The project references form a cycle that includes the project {Path0}."));
    }

    [Test]
    public void TestSourceFromFile()
    {
        string FilePath = WriteSource("namespace My; public class Account { }", Encoding.UTF8);
        CodeBase CodeBase = CreateCodeBaseWithFile(FilePath, SourceFile.ComputeChecksum("namespace My; public class Account { }"));

        bool IsBuilt = Build(CodeBase, out ImmutableArray<Compilation> Compilations, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.True, Message);
        Assert.That(Compilations[0].SyntaxTrees.Single().FilePath, Is.EqualTo(FilePath));
        Assert.That(Compilations[0].GetTypeByMetadataName("My.Account"), Is.Not.Null);
    }

    [Test]
    public void TestSourceFromFileWithoutBom()
    {
        const string Text = "namespace My; public class Caf\u00E9 { }";

        string FilePath = WriteSource(Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        CodeBase CodeBase = CreateCodeBaseWithFile(FilePath, SourceFile.ComputeChecksum(Text));

        bool IsBuilt = Build(CodeBase, out _, out string Message);

        Assert.That(IsBuilt, Is.True, Message);
    }

    [Test]
    public void TestChangedSource()
    {
        string FilePath = WriteSource("namespace My; public class Account { }", Encoding.UTF8);
        CodeBase CodeBase = CreateCodeBaseWithFile(FilePath, SourceFile.ComputeChecksum("namespace My;"));

        bool IsBuilt = Build(CodeBase, out _, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.False);
        Assert.That(Message, Is.EqualTo($"The file {FilePath} of the project {Sample.ProjectFilePath} has changed since the code base was created."));
    }

    [Test]
    public void TestMissingSource()
    {
        string FilePath = Path.Combine(WorkingDirectory, "Missing.cs");
        CodeBase CodeBase = CreateCodeBaseWithFile(FilePath, []);

        bool IsBuilt = Build(CodeBase, out _, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.False);
        Assert.That(Message, Does.StartWith($"The file {FilePath} of the project {Sample.ProjectFilePath} could not be read: "));
        Assert.That(Message, Does.EndWith("."));
    }

    [Test]
    public void TestMissingReference()
    {
        string FilePath = Path.Combine(WorkingDirectory, "Missing.dll");
        CodeBase CodeBase = CreateCodeBaseWithReference(FilePath);

        bool IsBuilt = Build(CodeBase, out _, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.False);
        Assert.That(Message, Is.EqualTo($"The metadata reference {FilePath} of the project {Sample.ProjectFilePath} could not be loaded: the file doesn't exist."));
    }

    [Test]
    public void TestInvalidReference()
    {
        string FilePath = Path.Combine(WorkingDirectory, "Invalid.dll");
        File.WriteAllText(FilePath, "not an assembly");
        CodeBase CodeBase = CreateCodeBaseWithReference(FilePath);

        bool IsBuilt = Build(CodeBase, out _, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.False);
        Assert.That(Message, Does.StartWith($"The metadata reference {FilePath} of the project {Sample.ProjectFilePath} could not be loaded: "));
    }

    [Test]
    public void TestReferenceProperties()
    {
        ProjectData Project = Sample.CreateProject("namespace My; public class A { }") with
        {
            MetadataReferences = [new MetadataReferenceData { FilePath = Sample.CoreLibraryPath, Aliases = ["global", "Core"] }],
        };

        bool IsBuilt = Build(Sample.CreateCodeBase(Project), out ImmutableArray<Compilation> Compilations, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.True, Message);
        Assert.That(Compilations[0].References.Single().Properties.Aliases, Is.EqualTo(["global", "Core"]));
    }

    [Test]
    public void TestInvalidAlias()
    {
        ProjectData Project = Sample.CreateProject(LibrarySource) with
        {
            MetadataReferences = [new MetadataReferenceData { FilePath = Sample.CoreLibraryPath, Aliases = [string.Empty] }],
        };

        bool IsBuilt = Build(Sample.CreateCodeBase(Project), out ImmutableArray<Compilation> Compilations, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.False);
        Assert.That(Compilations, Is.Empty);
        Assert.That(Message, Does.StartWith("The options of the project are not supported: "));
    }

    [Test]
    public void TestInvalidProjectAlias()
    {
        CodeBase CodeBase = CreateReferencingCodeBase(0, [string.Empty]);

        bool IsBuilt = Build(CodeBase, out _, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.False);
        Assert.That(Message, Does.StartWith("The options of the project are not supported: "));
    }

    [Test]
    public void TestDuplicateAssembly()
    {
        CodeBase CodeBase = Sample.CreateCodeBase(Sample.CreateProject(LibrarySource),
                                                  Sample.CreateProject(LibrarySource, Sample.OtherProjectFilePath, Sample.AssemblyName.ToUpperInvariant(), Sample.OtherSourceFilePath));

        bool IsBuilt = Build(CodeBase, out _, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.False);
        Assert.That(Message, Is.EqualTo($"The projects {Sample.ProjectFilePath} and {Sample.OtherProjectFilePath} both produce the assembly {Sample.AssemblyName.ToUpperInvariant()}, version 0.0.0.0."));
    }

    [Test]
    public void TestOptions()
    {
        ProjectData Project = Sample.CreateProject("#if FOO\nnamespace My; public class A { }\n#endif") with
        {
            ParseOptions = new ParseOptionsData { LanguageVersion = LanguageVersion.CSharp12, DocumentationMode = DocumentationMode.Diagnose, PreprocessorSymbols = ["FOO"], Features = ImmutableDictionary<string, string>.Empty.Add("Feature", "on") },
            CompilationOptions = new CompilationOptionsData { OutputKind = OutputKind.ConsoleApplication, AllowUnsafe = true, CheckOverflow = true, Platform = Platform.X64, NullableContextOptions = NullableContextOptions.Warnings, GeneralDiagnosticOption = ReportDiagnostic.Warn, SpecificDiagnosticOptions = ImmutableDictionary<string, ReportDiagnostic>.Empty.Add("CS0168", ReportDiagnostic.Error) },
        };

        _ = Build(Sample.CreateCodeBase(Project), out ImmutableArray<Compilation> Compilations, out _);
        CSharpCompilation Compilation = (CSharpCompilation)Compilations[0];
        CSharpParseOptions ParseOptions = (CSharpParseOptions)Compilation.SyntaxTrees[0].Options;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(ParseOptions.LanguageVersion, Is.EqualTo(LanguageVersion.CSharp12));
        Assert.That(ParseOptions.DocumentationMode, Is.EqualTo(DocumentationMode.Diagnose));
        Assert.That(ParseOptions.PreprocessorSymbolNames, Is.EqualTo(["FOO"]));
        Assert.That(ParseOptions.Features, Does.ContainKey("Feature"));
        Assert.That(ParseOptions.Kind, Is.EqualTo(SourceCodeKind.Regular));
        Assert.That(Compilation.Options.OutputKind, Is.EqualTo(OutputKind.ConsoleApplication));
        Assert.That(Compilation.Options.AllowUnsafe, Is.True);
        Assert.That(Compilation.Options.CheckOverflow, Is.True);
        Assert.That(Compilation.Options.Platform, Is.EqualTo(Platform.X64));
        Assert.That(Compilation.Options.NullableContextOptions, Is.EqualTo(NullableContextOptions.Warnings));
        Assert.That(Compilation.Options.GeneralDiagnosticOption, Is.EqualTo(ReportDiagnostic.Warn));
        Assert.That(Compilation.Options.SpecificDiagnosticOptions["CS0168"], Is.EqualTo(ReportDiagnostic.Error));
        Assert.That(Compilation.GetTypeByMetadataName("My.A"), Is.Not.Null);
    }

    [Test]
    public void TestUnknownLanguageVersion()
    {
        ProjectData Project = Sample.CreateProject("namespace My; public class A { }") with
        {
            ParseOptions = new ParseOptionsData { LanguageVersion = (LanguageVersion)99999 },
        };

        bool IsBuilt = Build(Sample.CreateCodeBase(Project), out ImmutableArray<Compilation> Compilations, out string Message);
        ImmutableArray<VerificationDiagnostic> Errors = CompilationBuilder.GetErrors(Compilations, new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.True, Message);
        Assert.That(Errors.Select(p => p.Id), Does.Contain("CS8192"));
    }

    [Test]
    public void TestUnknownOptionValue()
    {
        ProjectData Project = Sample.CreateProject("namespace My; public class A { }") with
        {
            CompilationOptions = new CompilationOptionsData { OutputKind = (OutputKind)99 },
        };

        bool IsBuilt = Build(Sample.CreateCodeBase(Project), out ImmutableArray<Compilation> Compilations, out string Message);
        ImmutableArray<VerificationDiagnostic> Errors = CompilationBuilder.GetErrors(Compilations, new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBuilt, Is.True, Message);
        Assert.That(Errors.Select(p => p.Id), Is.EqualTo(["CS7088"]), "Roslyn reports an unknown value as a C# error.");
    }

    [Test]
    public void TestErrors()
    {
        const string Source = "namespace My; public class A { public void M() { int unused; y = 1; } }";

        ProjectData Project = Sample.CreateProject(Source) with
        {
            CompilationOptions = new CompilationOptionsData { OutputKind = OutputKind.DynamicallyLinkedLibrary, GeneralDiagnosticOption = ReportDiagnostic.Error },
        };
        int HeartbeatCount = 0;

        _ = Build(Sample.CreateCodeBase(Project), out ImmutableArray<Compilation> Compilations, out _);
        ImmutableArray<VerificationDiagnostic> Errors = CompilationBuilder.GetErrors(Compilations, new HeartbeatMonitor(() => HeartbeatCount++), CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Errors.Select(p => p.Id), Is.EqualTo(["CS0103"]), "The warning CS0168 treated as an error is not reported.");
        Assert.That(Errors[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
        Assert.That(Errors[0].Location.FilePath, Is.EqualTo(Sample.SourceFilePath));
        Assert.That(Errors[0].Location.Span.Start, Is.EqualTo(Source.IndexOf("y =", StringComparison.Ordinal)));
        Assert.That(Errors[0].RelatedLocations, Is.Empty);
        Assert.That(HeartbeatCount, Is.EqualTo(1));
    }

    [Test]
    public void TestIsError()
    {
        Diagnostic Error = Diagnostic.Create("CS0103", "Compiler", "Error.", DiagnosticSeverity.Error, DiagnosticSeverity.Error, isEnabledByDefault: true, warningLevel: 0);
        Diagnostic WarningAsError = Diagnostic.Create("CS0168", "Compiler", "Warning.", DiagnosticSeverity.Error, DiagnosticSeverity.Warning, isEnabledByDefault: true, warningLevel: 0);
        Diagnostic Warning = Diagnostic.Create("CS0168", "Compiler", "Warning.", DiagnosticSeverity.Warning, DiagnosticSeverity.Warning, isEnabledByDefault: true, warningLevel: 3);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(CompilationBuilder.IsError(Error), Is.True);
        Assert.That(WarningAsError.IsWarningAsError, Is.True);
        Assert.That(CompilationBuilder.IsError(WarningAsError), Is.False);
        Assert.That(CompilationBuilder.IsError(Warning), Is.False);
    }

    [Test]
    public void TestErrorWithoutLocation()
    {
        ProjectData Project = Sample.CreateProject("namespace My; public class A { }") with
        {
            CompilationOptions = new CompilationOptionsData { OutputKind = OutputKind.ConsoleApplication },
        };

        _ = Build(Sample.CreateCodeBase(Project), out ImmutableArray<Compilation> Compilations, out _);
        ImmutableArray<VerificationDiagnostic> Errors = CompilationBuilder.GetErrors(Compilations, new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Errors.Select(p => p.Id), Is.EqualTo(["CS5001"]), "A program without Main has an error without location.");
        Assert.That(Errors[0].Location, Is.EqualTo(SourceSpan.Empty));
    }

    [Test]
    public void TestHeartbeatAfterEachTree()
    {
        ProjectData Project = Sample.CreateProject(LibrarySource) with
        {
            SourceFiles = [new SourceFile { FilePath = "A.cs", Text = string.Empty }, new SourceFile { FilePath = "B.cs", Text = string.Empty }],
        };
        int HeartbeatCount = 0;

        _ = CompilationBuilder.TryBuild(Sample.CreateCodeBase(Project), new MetadataReferenceCache(), new HeartbeatMonitor(() => HeartbeatCount++), CancellationToken.None, out _, out _);

        Assert.That(HeartbeatCount, Is.EqualTo(2));
    }

    [Test]
    public void TestCancellation()
    {
        using CancellationTokenSource Source = new();
        Source.Cancel();

        Assert.That(() => CompilationBuilder.TryBuild(Sample.CreateCodeBase(Sample.CreateProject(LibrarySource)), new MetadataReferenceCache(), new HeartbeatMonitor(Sample.NoHeartbeat), Source.Token, out _, out _),
                    Throws.InstanceOf<OperationCanceledException>());
    }

    private static bool Build(CodeBase codeBase, out ImmutableArray<Compilation> compilations, out string message)
        => CompilationBuilder.TryBuild(codeBase, new MetadataReferenceCache(), new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None, out compilations, out message);

    private static string GetOrderMessage(ImmutableArray<ProjectData> projects)
    {
        _ = CompilationBuilder.TryGetBuildOrder(projects, out _, out string Message);
        return Message;
    }

    private static ProjectData CreateProject(int index, ImmutableArray<int> referencedIndexes)
        => new()
        {
            ProjectFilePath = $@"C:\P{index}.csproj",
            ProjectReferences = [.. referencedIndexes.Select(p => new ProjectReferenceData { ProjectIndex = p })],
        };

    private static CodeBase CreateReferencingCodeBase(int referencingIndex, ImmutableArray<string> aliases)
    {
        ProjectData Application = Sample.CreateProject(ApplicationSource) with
        {
            ProjectReferences = [new ProjectReferenceData { ProjectIndex = 1 - referencingIndex, Aliases = aliases }],
        };
        ProjectData Library = Sample.CreateProject(LibrarySource, Sample.OtherProjectFilePath, Sample.OtherAssemblyName, Sample.OtherSourceFilePath);

        return Sample.CreateCodeBase(Application, Library);
    }

    private string WriteSource(string text, Encoding encoding)
    {
        string FilePath = Path.Combine(WorkingDirectory, "Source.cs");
        File.WriteAllText(FilePath, text, encoding);
        return FilePath;
    }

    private static CodeBase CreateCodeBaseWithFile(string filePath, byte[] checksum)
        => Sample.CreateCodeBase(Sample.CreateProject(string.Empty) with { SourceFiles = [new SourceFile { FilePath = filePath, Checksum = checksum }] });

    private static CodeBase CreateCodeBaseWithReference(string filePath)
        => Sample.CreateCodeBase(Sample.CreateProject(LibrarySource) with { MetadataReferences = [new MetadataReferenceData { FilePath = filePath }] });
}
