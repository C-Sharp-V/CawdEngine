namespace CSharpV.Cawd.Engine.Test;

using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using CSharpV.Cawd.Translation;
using NUnit.Framework;

[TestFixture]
internal class DafnyFileWriterTest
{
    private const string FirstName = "c_0123456789abcdef.dfy";
    private const string SecondName = "i_fedcba9876543210.dfy";
    private const string Content = "class é { }";

    private string WorkingDirectory = string.Empty;

    [SetUp]
    public void SetUp()
        => WorkingDirectory = Sample.CreateWorkingDirectory();

    [TearDown]
    public void TearDown()
        => Sample.DeleteWorkingDirectory(WorkingDirectory);

    [Test]
    public void TestWrite()
    {
        string RunDirectory = Path.Combine(WorkingDirectory, "Run");
        int HeartbeatCount = 0;

        bool IsWritten = DafnyFileWriter.TryWrite(RunDirectory, CreateFiles(), new HeartbeatMonitor(() => HeartbeatCount++), CancellationToken.None, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsWritten, Is.True, Message);
        Assert.That(Message, Is.Empty);
        Assert.That(File.ReadAllBytes(Path.Combine(RunDirectory, FirstName)), Is.EqualTo("class é { }"u8.ToArray()), "The file is UTF-8 without byte order mark.");
        Assert.That(File.ReadAllText(Path.Combine(RunDirectory, DafnyFileWriter.ResponseFileName)), Is.EqualTo($"\"{FirstName}\"{Environment.NewLine}\"{SecondName}\"{Environment.NewLine}"));
        Assert.That(HeartbeatCount, Is.EqualTo(2));
    }

    [Test]
    public void TestWriteFailure()
    {
        string RunDirectory = Path.Combine(WorkingDirectory, "Run");
        File.WriteAllText(RunDirectory, string.Empty);

        bool IsWritten = DafnyFileWriter.TryWrite(RunDirectory, CreateFiles(), new HeartbeatMonitor(Sample.NoHeartbeat), CancellationToken.None, out string Message);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsWritten, Is.False);
        Assert.That(Message, Does.StartWith("The Dafny files could not be written: "));
    }

    [Test]
    public void TestCancellation()
    {
        using CancellationTokenSource Source = new();
        HeartbeatMonitor Monitor = new(Source.Cancel);

        Assert.That(() => DafnyFileWriter.TryWrite(Path.Combine(WorkingDirectory, "Run"), CreateFiles(), Monitor, Source.Token, out _), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(File.Exists(Path.Combine(WorkingDirectory, "Run", SecondName)), Is.False, "The cancellation is checked after each file.");
    }

    private static ImmutableArray<DafnyFile> CreateFiles()
        => [new DafnyFile { Name = FirstName, Content = Content }, new DafnyFile { Name = SecondName, Content = string.Empty }];
}
