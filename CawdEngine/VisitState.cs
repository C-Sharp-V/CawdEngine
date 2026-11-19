namespace CSharpV.Cawd.Engine;

/// <summary>
/// Represents the state of a project while the build order is computed.
/// </summary>
internal enum VisitState
{
    /// <summary>
    /// The project has not been visited.
    /// </summary>
    NotVisited,

    /// <summary>
    /// The projects that the project references are being visited.
    /// </summary>
    InProgress,

    /// <summary>
    /// The project and the projects it references have been visited.
    /// </summary>
    Done,
}
