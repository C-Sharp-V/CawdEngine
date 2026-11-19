namespace CSharpV.Cawd.Engine;

using System;
using System.IO;
using System.Security.Cryptography;
using CSharpV.Cawd.Translation;

/// <summary>
/// Writes the Dafny library of the CAWD framework to a file.
/// </summary>
internal static class FrameworkLibrary
{
    /// <summary>
    /// Writes the framework library in a directory, unless a file with the same content is already there.
    /// </summary>
    /// <param name="workingDirectory">The directory.</param>
    /// <param name="path">The full path of the library, if successful.</param>
    /// <param name="message">The message of the failure, if not successful.</param>
    /// <returns><see langword="true"/> if the library is written; otherwise, <see langword="false"/>.</returns>
    public static bool TryWrite(string workingDirectory, out string path, out string message)
    {
        try
        {
            byte[] Content = ReadContent();

            _ = Directory.CreateDirectory(workingDirectory);
            path = Path.GetFullPath(Path.Combine(workingDirectory, GetFileName(Content)));

            if (!File.Exists(path))
                WriteAtomically(path, Content);
        }
        catch (Exception args) when (args is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            path = string.Empty;
            message = $"The framework library could not be written: {Reasons.FromException(args)}.";
            return false;
        }

        message = string.Empty;
        return true;
    }

    /// <summary>
    /// Gets the name of the file of the framework library.
    /// </summary>
    /// <param name="content">The content of the library.</param>
    /// <returns>The name, with the first 8 bytes of the SHA-256 hash of the content in upper-case hexadecimal.</returns>
    public static string GetFileName(byte[] content)
        => $"CawdFramework-{Convert.ToHexString(SHA256.HashData(content), 0, 8)}.doo";

    private static byte[] ReadContent()
    {
        using Stream LibraryStream = Translator.OpenFrameworkLibrary();
        using MemoryStream Buffer = new();

        LibraryStream.CopyTo(Buffer);
        return Buffer.ToArray();
    }

    /// <summary>
    /// Writes a file to a temporary file in the same directory, then renames it, so that another process never sees a partial file.
    /// If the file already exists when it is renamed, the existing file is kept.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="content">The content of the file.</param>
    /// <exception cref="IOException">An I/O error prevents writing or renaming the file.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the directory or to the file is denied.</exception>
    internal static void WriteAtomically(string path, byte[] content)
    {
        string TemporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

        File.WriteAllBytes(TemporaryPath, content);

        try
        {
            File.Move(TemporaryPath, path, overwrite: false);
        }
        catch (IOException) when (File.Exists(path))
        {
            // Another verifier wrote the same library first: its file is used.
            DeleteQuietly(TemporaryPath);
        }
        catch
        {
            DeleteQuietly(TemporaryPath);
            throw;
        }
    }

    /// <summary>
    /// Deletes a file, and ignores a failure to delete it.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    internal static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception)
        {
            // A temporary file left behind is removed by a later cleanup of the working directory.
        }
    }
}
