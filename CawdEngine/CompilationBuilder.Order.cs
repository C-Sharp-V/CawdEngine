namespace CSharpV.Cawd.Engine;

using System.Collections.Generic;
using System.Collections.Immutable;
using CSharpV.Cawd.Interface;

/// <summary>
/// Orders the projects so that each project is built after the projects it references.
/// </summary>
internal static partial class CompilationBuilder
{
    /// <summary>
    /// Gets the indexes of the projects in an order where each project comes after the projects it references.
    /// </summary>
    /// <param name="projects">The projects.</param>
    /// <param name="buildOrder">The indexes of the projects, if successful.</param>
    /// <param name="message">The reason of the failure, if not successful.</param>
    /// <returns><see langword="true"/> if the references are valid and don't form a cycle; otherwise, <see langword="false"/>.</returns>
    public static bool TryGetBuildOrder(ImmutableArray<ProjectData> projects, out ImmutableArray<int> buildOrder, out string message)
    {
        buildOrder = [];

        if (!TryCheckReferenceIndexes(projects, out message))
            return false;

        VisitState[] StateList = new VisitState[projects.Length];
        List<int> OrderList = [];

        for (int i = 0; i < projects.Length; i++)
        {
            if (!TryVisit(projects, i, StateList, OrderList, out message))
                return false;
        }

        buildOrder = [.. OrderList];
        return true;
    }

    private static bool TryCheckReferenceIndexes(ImmutableArray<ProjectData> projects, out string message)
    {
        for (int i = 0; i < projects.Length; i++)
        {
            foreach (ProjectReferenceData Reference in projects[i].ProjectReferences)
            {
                if (Reference.ProjectIndex < 0 || Reference.ProjectIndex >= projects.Length)
                {
                    message = $"The project {projects[i].ProjectFilePath} references the project at index {Reference.ProjectIndex}, which doesn't exist.";
                    return false;
                }

                if (Reference.ProjectIndex == i)
                {
                    message = $"The project {projects[i].ProjectFilePath} references itself.";
                    return false;
                }
            }
        }

        message = string.Empty;
        return true;
    }

    private static bool TryVisit(ImmutableArray<ProjectData> projects, int index, VisitState[] stateList, List<int> orderList, out string message)
    {
        message = string.Empty;

        if (stateList[index] == VisitState.Done)
            return true;

        if (stateList[index] == VisitState.InProgress)
        {
            message = $"The project references form a cycle that includes the project {projects[index].ProjectFilePath}.";
            return false;
        }

        stateList[index] = VisitState.InProgress;

        foreach (ProjectReferenceData Reference in projects[index].ProjectReferences)
        {
            if (!TryVisit(projects, Reference.ProjectIndex, stateList, orderList, out message))
                return false;
        }

        stateList[index] = VisitState.Done;
        orderList.Add(index);
        return true;
    }
}
