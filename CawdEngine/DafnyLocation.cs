namespace CSharpV.Cawd.Engine;

using System.Diagnostics;

/// <summary>
/// Represents the location of a diagnostic of Dafny.
/// </summary>
/// <param name="FileName">The name of the Dafny file, or an empty string if the diagnostic has no file.</param>
/// <param name="StartLine">The line of the start, starting at 1.</param>
/// <param name="StartCharacter">The character of the start in its line, starting at 0, in UTF-16 code units.</param>
/// <param name="EndLine">The line of the end, starting at 1.</param>
/// <param name="EndCharacter">The character of the end in its line, starting at 0, in UTF-16 code units.</param>
[DebuggerDisplay("{FileName,nq}({StartLine})")]
internal sealed record DafnyLocation(string FileName, int StartLine, int StartCharacter, int EndLine, int EndCharacter)
{
    /// <summary>
    /// Gets the location of a diagnostic that has no file.
    /// </summary>
    public static DafnyLocation Empty { get; } = new(string.Empty, 0, 0, 0, 0);
}
