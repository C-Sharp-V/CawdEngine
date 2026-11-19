namespace CSharpV.Cawd.Engine;

using System;

/// <summary>
/// Formats the reasons of failures inserted in the messages of the engine.
/// </summary>
internal static class Reasons
{
    /// <summary>
    /// Gets the message of an exception, without its final period, so that it can be inserted in a sentence.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The message.</returns>
    public static string FromException(Exception exception)
        => exception.Message.TrimEnd().TrimEnd('.');
}
