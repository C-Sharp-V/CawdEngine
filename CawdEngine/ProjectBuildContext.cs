namespace CSharpV.Cawd.Engine;

using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;

/// <summary>
/// Represents the values needed to create the compilation of a project.
/// </summary>
/// <param name="Project">The project.</param>
/// <param name="CompilationList">The compilations of all the projects, indexed by project, where the compilations of the referenced projects are already created.</param>
/// <param name="ReferenceCache">The cache of metadata references.</param>
/// <param name="Monitor">The heartbeat of the verification.</param>
/// <param name="CancellationToken">The cancellation token.</param>
[DebuggerDisplay("{Project.ProjectFilePath,nq}")]
internal sealed record ProjectBuildContext(ProjectData Project,
                                           IReadOnlyList<Compilation> CompilationList,
                                           MetadataReferenceCache ReferenceCache,
                                           HeartbeatMonitor Monitor,
                                           CancellationToken CancellationToken);
