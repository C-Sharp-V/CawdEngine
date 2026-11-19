namespace CSharpV.Cawd.Engine;

using System;
using Microsoft.CodeAnalysis;

/// <summary>
/// Represents a metadata reference kept by <see cref="MetadataReferenceCache"/>, with the state of its file when it was created.
/// </summary>
/// <param name="Length">The size of the file.</param>
/// <param name="LastWriteTimeUtc">The last write time of the file.</param>
/// <param name="Reference">The reference.</param>
internal sealed record CachedReference(long Length, DateTime LastWriteTimeUtc, PortableExecutableReference Reference);
