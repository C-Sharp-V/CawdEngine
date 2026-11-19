namespace CSharpV.Cawd.Engine.Test;

using System;
using System.IO;
using CSharpV.Cawd.Translation;
using NUnit.Framework;

[TestFixture]
internal class FrameworkLibraryTest
{
    private string WorkingDirectory = string.Empty;

    [SetUp]
    public void SetUp()
        => WorkingDirectory = Sample.CreateWorkingDirectory();

    [TearDown]
    public void TearDown()
        => Sample.DeleteWorkingDirectory(WorkingDirectory);

    [Test]
    public void TestFileName()
        => Assert.That(FrameworkLibrary.GetFileName([1, 2, 3]), Is.EqualTo("CawdFramework-039058C6F2C0CB49.doo"));

    [Test]
    public void TestWrite()
    {
        string Directory = Path.Combine(WorkingDirectory, "New");

        bool IsWritten = FrameworkLibrary.TryWrite(Directory, out string LibraryPath, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsWritten, Is.True, Message);
        Assert.That(Message, Is.Empty);
        Assert.That(Path.IsPathFullyQualified(LibraryPath), Is.True);
        Assert.That(Path.GetFileName(LibraryPath), Is.EqualTo(FrameworkLibrary.GetFileName(ReadLibrary())));
        Assert.That(File.ReadAllBytes(LibraryPath), Is.EqualTo(ReadLibrary()));
        Assert.That(System.IO.Directory.GetFiles(Directory), Has.Length.EqualTo(1), "The temporary file is renamed.");
    }

    [Test]
    public void TestExistingFileIsReused()
    {
        string ExistingPath = Path.Combine(WorkingDirectory, FrameworkLibrary.GetFileName(ReadLibrary()));
        File.WriteAllText(ExistingPath, "existing");

        bool IsWritten = FrameworkLibrary.TryWrite(WorkingDirectory, out string LibraryPath, out _);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsWritten, Is.True);
        Assert.That(LibraryPath, Is.EqualTo(ExistingPath));
        Assert.That(File.ReadAllText(ExistingPath), Is.EqualTo("existing"));
    }

    [Test]
    public void TestWriteFailure()
    {
        string FilePath = Path.Combine(WorkingDirectory, "File");
        File.WriteAllText(FilePath, string.Empty);

        bool IsWritten = FrameworkLibrary.TryWrite(FilePath, out string LibraryPath, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsWritten, Is.False);
        Assert.That(LibraryPath, Is.Empty);
        Assert.That(Message, Does.StartWith("The framework library could not be written: "));
        Assert.That(Message, Does.Not.EndWith(".."));
    }

    [Test]
    public void TestRenameOntoExistingFile()
    {
        string FilePath = Path.Combine(WorkingDirectory, "CawdFramework-0123456789ABCDEF.doo");
        File.WriteAllText(FilePath, "existing");

        FrameworkLibrary.WriteAtomically(FilePath, [1, 2, 3]);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(File.ReadAllText(FilePath), Is.EqualTo("existing"), "The file written first is kept.");
        Assert.That(Directory.GetFiles(WorkingDirectory, "*.tmp"), Is.Empty, "The temporary file is deleted.");
    }

    [Test]
    public void TestRenameFailure()
    {
        string DirectoryPath = Path.Combine(WorkingDirectory, "CawdFramework-0123456789ABCDEF.doo");
        _ = Directory.CreateDirectory(DirectoryPath);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => FrameworkLibrary.WriteAtomically(DirectoryPath, [1, 2, 3]), Throws.InstanceOf<IOException>().Or.InstanceOf<UnauthorizedAccessException>());
        Assert.That(Directory.GetFiles(WorkingDirectory, "*.tmp"), Is.Empty, "The temporary file is deleted.");
    }

    [Test]
    public void TestDeleteQuietly()
    {
        string FilePath = Path.Combine(WorkingDirectory, "Locked.tmp");

        DeleteLockedFile(FilePath);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(File.Exists(FilePath), Is.True, "A file that can't be deleted is left behind.");
        Assert.That(() => FrameworkLibrary.DeleteQuietly(FilePath), Throws.Nothing);
        Assert.That(File.Exists(FilePath), Is.False);
    }

    private static void DeleteLockedFile(string filePath)
    {
        using FileStream Locked = new(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);

        FrameworkLibrary.DeleteQuietly(filePath);
    }

    private static byte[] ReadLibrary()
    {
        using Stream LibraryStream = Translator.OpenFrameworkLibrary();
        using MemoryStream Buffer = new();
        LibraryStream.CopyTo(Buffer);
        return Buffer.ToArray();
    }
}
