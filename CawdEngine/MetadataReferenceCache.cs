namespace CSharpV.Cawd.Engine;

using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Microsoft.CodeAnalysis;

/// <summary>
/// Keeps the metadata references created by the verifications, and creates them again when their file changes.
/// </summary>
internal sealed class MetadataReferenceCache
{
    /// <summary>
    /// Gets the reference to an assembly file, from the cache if the file hasn't changed.
    /// </summary>
    /// <param name="filePath">The path of the file.</param>
    /// <param name="reference">The reference, if successful.</param>
    /// <param name="reason">The reason of the failure, if not successful.</param>
    /// <returns><see langword="true"/> if the reference was obtained; otherwise, <see langword="false"/>.</returns>
    public bool TryGet(string filePath, [NotNullWhen(true)] out PortableExecutableReference? reference, out string reason)
    {
        try
        {
            FileInfo Info = new(filePath);

            if (!Info.Exists)
            {
                reference = null;
                reason = "the file doesn't exist";
                return false;
            }

            if (ReferenceTable.TryGetValue(filePath, out CachedReference? Cached) &&
                Cached.Length == Info.Length &&
                Cached.LastWriteTimeUtc == Info.LastWriteTimeUtc)
            {
                reference = Cached.Reference;
                reason = string.Empty;
                return true;
            }

            reference = CreateReference(filePath);
            ReferenceTable[filePath] = new CachedReference(Info.Length, Info.LastWriteTimeUtc, reference);
            reason = string.Empty;
            return true;
        }
        catch (Exception args) when (args is IOException or UnauthorizedAccessException or BadImageFormatException or ArgumentException or NotSupportedException)
        {
            reference = null;
            reason = Reasons.FromException(args);
            return false;
        }
    }

    private static PortableExecutableReference CreateReference(string filePath)
    {
        PortableExecutableReference Reference = MetadataReference.CreateFromFile(filePath);

        // Reading the identifier of each module loads the metadata, and throws if the file is not a valid assembly.
        if (Reference.GetMetadata() is AssemblyMetadata Metadata)
        {
            foreach (ModuleMetadata Module in Metadata.GetModules())
                _ = Module.GetModuleVersionId();
        }

        return Reference;
    }

    private readonly ConcurrentDictionary<string, CachedReference> ReferenceTable = new(StringComparer.Ordinal);
}
