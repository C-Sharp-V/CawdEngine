namespace CSharpV.Cawd.Engine.Test;

using System;
using System.IO;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

[TestFixture]
internal class MetadataReferenceCacheTest
{
    private string WorkingDirectory = string.Empty;

    [SetUp]
    public void SetUp()
        => WorkingDirectory = Sample.CreateWorkingDirectory();

    [TearDown]
    public void TearDown()
        => Sample.DeleteWorkingDirectory(WorkingDirectory);

    [Test]
    public void TestCache()
    {
        string FilePath = Path.Combine(WorkingDirectory, "Library.dll");
        File.Copy(Sample.CoreLibraryPath, FilePath);
        MetadataReferenceCache Cache = new();

        _ = Cache.TryGet(FilePath, out PortableExecutableReference? First, out _);
        _ = Cache.TryGet(FilePath, out PortableExecutableReference? Unchanged, out string UnchangedReason);
        File.SetLastWriteTimeUtc(FilePath, DateTime.UtcNow.AddMinutes(1));
        _ = Cache.TryGet(FilePath, out PortableExecutableReference? Changed, out string Reason);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(First, Is.Not.Null);
        Assert.That(Unchanged, Is.SameAs(First));
        Assert.That(UnchangedReason, Is.Empty);
        Assert.That(Changed, Is.Not.Null);
        Assert.That(Changed, Is.Not.SameAs(First));
        Assert.That(Reason, Is.Empty);
    }

    [Test]
    public void TestInvalidPath()
    {
        MetadataReferenceCache Cache = new();

        bool IsFound = Cache.TryGet(string.Empty, out PortableExecutableReference? Reference, out string Reason);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsFound, Is.False);
        Assert.That(Reference, Is.Null);
        Assert.That(Reason, Is.Not.Empty);
    }
}
