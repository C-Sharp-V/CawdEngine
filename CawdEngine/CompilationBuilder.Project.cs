namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using CSharpV.Cawd.Interface;
using CSharpV.StrykerTools;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

/// <content>
/// Creates the compilation of one project.
/// </content>
internal static partial class CompilationBuilder
{
    /// <summary>
    /// The beginning of the message of a failure when Roslyn rejects the options of a project.
    /// </summary>
    public const string UnsupportedOptionsMessage = "The options of the project are not supported: ";

    private static bool TryBuildProject(ProjectBuildContext context, [NotNullWhen(true)] out Compilation? compilation, out string message)
    {
        // Roslyn reports most invalid values as C# errors, but throws for some of them, such as an empty alias.
        try
        {
            return TryBuildProjectWithOptions(context, out compilation, out message);
        }
        catch (ArgumentException args)
        {
            compilation = null;
            message = $"{UnsupportedOptionsMessage}{args.Message}";
            return false;
        }
    }

    private static bool TryBuildProjectWithOptions(ProjectBuildContext context, [NotNullWhen(true)] out Compilation? compilation, out string message)
    {
        compilation = null;
        ProjectData Project = context.Project;
        CSharpParseOptions ParseOptions = CreateParseOptions(Project.ParseOptions);
        List<SyntaxTree> SyntaxTreeList = [];

        foreach (SourceFile File in Project.SourceFiles)
        {
            if (!TryParseSource(context, File, ParseOptions, out SyntaxTree? Tree, out message))
                return false;

            SyntaxTreeList.Add(Tree);
            context.Monitor.Beat();
        }

        if (!TryGetReferences(context, out List<MetadataReference> ReferenceList, out message))
            return false;

        compilation = CSharpCompilation.Create(Project.AssemblyName, SyntaxTreeList, ReferenceList, CreateCompilationOptions(Project.CompilationOptions));
        return true;
    }

    private static CSharpParseOptions CreateParseOptions(ParseOptionsData data)
        => new CSharpParseOptions(data.LanguageVersion, data.DocumentationMode, SourceCodeKind.Regular, data.PreprocessorSymbols).WithFeatures(data.Features);

    private static CSharpCompilationOptions CreateCompilationOptions(CompilationOptionsData data)
        => new(data.OutputKind,
               specificDiagnosticOptions: data.SpecificDiagnosticOptions,
               generalDiagnosticOption: data.GeneralDiagnosticOption,
               platform: data.Platform,
               allowUnsafe: data.AllowUnsafe,
               checkOverflow: data.CheckOverflow,
               nullableContextOptions: data.NullableContextOptions);

    private static bool TryParseSource(ProjectBuildContext context, SourceFile file, CSharpParseOptions parseOptions, [NotNullWhen(true)] out SyntaxTree? tree, out string message)
    {
        tree = null;

        SourceText Text;

        if (file.Text is string FileText)
            Text = SourceText.From(FileText);
        else if (!TryReadSource(context.Project, file, out Text, out message))
            return false;

        tree = CSharpSyntaxTree.ParseText(Text, parseOptions, file.FilePath, context.CancellationToken);

        message = Always.EmptyString;
        return true;
    }

    private static bool TryReadSource(ProjectData project, SourceFile file, out SourceText text, out string message)
    {
        try
        {
            text = ReadSourceText(file.FilePath);
        }
        catch (Exception args) when (args is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            text = SourceText.From(Always.EmptyString);
            message = $"The file {file.FilePath} of the project {project.ProjectFilePath} could not be read: {Reasons.FromException(args)}.";
            return false;
        }

        if (!SourceFile.ComputeChecksum(text.ToString()).AsSpan().SequenceEqual(file.Checksum))
        {
            message = $"The file {file.FilePath} of the project {project.ProjectFilePath} has changed since the code base was created.";
            return false;
        }

        message = Always.EmptyString;
        return true;
    }

    private static SourceText ReadSourceText(string filePath)
    {
        using FileStream Stream = File.OpenRead(filePath);
        return SourceText.From(Stream);
    }

    private static bool TryGetReferences(ProjectBuildContext context, out List<MetadataReference> referenceList, out string message)
    {
        referenceList = [];

        foreach (MetadataReferenceData Reference in context.Project.MetadataReferences)
        {
            if (!context.ReferenceCache.TryGet(Reference.FilePath, out PortableExecutableReference? FileReference, out string Reason))
            {
                message = $"The metadata reference {Reference.FilePath} of the project {context.Project.ProjectFilePath} could not be loaded: {Reason}.";
                return false;
            }

            referenceList.Add(FileReference.WithAliases(Reference.Aliases).WithEmbedInteropTypes(Reference.EmbedInteropTypes));
        }

        foreach (ProjectReferenceData Reference in context.Project.ProjectReferences)
            referenceList.Add(context.CompilationList[Reference.ProjectIndex].ToMetadataReference(Reference.Aliases));

        message = Always.EmptyString;
        return true;
    }
}
