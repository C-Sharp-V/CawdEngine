namespace CSharpV.Cawd.Engine;

using System;
using System.Diagnostics;

/// <summary>
/// Represents the options of a <see cref="Verifier"/>.
/// </summary>
[DebuggerDisplay("{DafnyPath,nq}")]
public sealed class VerifierOptions
{
    #region Init
    /// <summary>
    /// Gets the options with all their default values.
    /// </summary>
    public static VerifierOptions Empty { get; } = new();
    #endregion

    #region Properties
    /// <summary>
    /// Gets the path of the Dafny executable. The default is empty, and the engine then searches for Dafny in the directories of the <c>PATH</c> environment variable.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public string DafnyPath { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); } = string.Empty;

    /// <summary>
    /// Gets the directory where the engine writes the framework library and the temporary files of each verification. The default is empty, for the <c>CSharpV.Cawd.Engine</c> subdirectory of the temporary directory.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public string WorkingDirectory { get; init => field = value ?? throw new ArgumentNullException(nameof(value)); } = string.Empty;

    /// <summary>
    /// Gets the number of cores that Dafny uses for one verification. The default is 0, for the default of Dafny.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int Cores { get; init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The number of cores cannot be negative."); }

    /// <summary>
    /// Gets the limit, in seconds, of the time spent verifying each assertion batch. The default is 0, for the default of Dafny.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int VerificationTimeLimit { get; init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "The verification time limit cannot be negative."); }
    #endregion
}
