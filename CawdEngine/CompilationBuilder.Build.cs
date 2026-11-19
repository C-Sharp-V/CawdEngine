namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Immutable;
using System.Threading;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;

/// <summary>
/// Converts a code base to Roslyn compilations.
/// </summary>
internal static partial class CompilationBuilder
{
    /// <summary>
    /// Creates the compilations of a code base, one per project, in the order of the projects.
    /// </summary>
    /// <param name="codeBase">The code base.</param>
    /// <param name="referenceCache">The cache of metadata references.</param>
    /// <param name="monitor">The heartbeat of the verification.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="compilations">The compilations, if successful.</param>
    /// <param name="message">The reason of the failure, if not successful.</param>
    /// <returns><see langword="true"/> if the compilations were created; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="OperationCanceledException">The verification is cancelled.</exception>
    public static bool TryBuild(CodeBase codeBase,
                                MetadataReferenceCache referenceCache,
                                HeartbeatMonitor monitor,
                                CancellationToken cancellationToken,
                                out ImmutableArray<Compilation> compilations,
                                out string message)
    {
        compilations = [];

        if (codeBase.Projects.IsEmpty)
        {
            message = "The code base contains no project.";
            return false;
        }

        if (!TryGetBuildOrder(codeBase.Projects, out ImmutableArray<int> BuildOrder, out message))
            return false;

        Compilation[] CompilationList = new Compilation[codeBase.Projects.Length];

        foreach (int Index in BuildOrder)
        {
            ProjectBuildContext Context = new(codeBase.Projects[Index], CompilationList, referenceCache, monitor, cancellationToken);

            if (!TryBuildProject(Context, out Compilation? Compilation, out message))
                return false;

            CompilationList[Index] = Compilation;
        }

        if (!TryCheckAssemblyIdentities(codeBase.Projects, CompilationList, out message))
            return false;

        compilations = [.. CompilationList];
        return true;
    }

    private static bool TryCheckAssemblyIdentities(ImmutableArray<ProjectData> projects, Compilation[] compilationList, out string message)
    {
        for (int i = 0; i < compilationList.Length; i++)
        {
            AssemblyIdentity Identity = compilationList[i].Assembly.Identity;

            for (int j = 0; j < i; j++)
            {
                AssemblyIdentity OtherIdentity = compilationList[j].Assembly.Identity;

                if (string.Equals(Identity.Name, OtherIdentity.Name, StringComparison.OrdinalIgnoreCase) && Identity.Version == OtherIdentity.Version)
                {
                    message = $"The projects {projects[j].ProjectFilePath} and {projects[i].ProjectFilePath} both produce the assembly {Identity.Name}, version {Identity.Version}.";
                    return false;
                }
            }
        }

        message = string.Empty;
        return true;
    }
}
