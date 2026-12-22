using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Linq;
using Ultron.Inference.LlamaCpp;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class LlamaCppServerProcessTests
{
    [Fact]
    public void StartInfoUsesArgumentListAndBindsOnlyToLoopback()
    {
        using var fixture = new TemporaryFiles();
        var info = LlamaCppServerProcess.CreateStartInfo(
            fixture.ExecutablePath, fixture.ModelPath, 8123, 4096);

        Assert.Equal(fixture.ExecutablePath, info.FileName);
        Assert.False(info.UseShellExecute);
        Assert.Equal(new[]
        {
            "--model", fixture.ModelPath,
            "--host", "127.0.0.1",
            "--port", "8123",
            "--ctx-size", "4096"
        }, info.ArgumentList.ToArray());
    }

    [Theory]
    [InlineData(80)]
    [InlineData(65536)]
    public void StartInfoRejectsPortsOutsideTheAllowedRange(int port)
    {
        using var fixture = new TemporaryFiles();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LlamaCppServerProcess.CreateStartInfo(
                fixture.ExecutablePath, fixture.ModelPath, port, 4096));
    }

    [Theory]
    [InlineData(255)]
    [InlineData(131073)]
    public void StartInfoRejectsInvalidContextSizes(int contextSize)
    {
        using var fixture = new TemporaryFiles();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LlamaCppServerProcess.CreateStartInfo(
                fixture.ExecutablePath, fixture.ModelPath, 8080, contextSize));
    }

    [Fact]
    public void StartupRejectsAnAlreadyOccupiedLoopbackPort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var exception = Assert.Throws<InvalidOperationException>(() =>
            LlamaCppServerProcess.EnsurePortAvailable(port));

        Assert.Contains("already in use", exception.Message);
    }

    [Fact]
    public void StartInfoRejectsMissingExecutableAndModel()
    {
        using var fixture = new TemporaryFiles();
        Assert.Throws<FileNotFoundException>(() =>
            LlamaCppServerProcess.CreateStartInfo(
                Path.Combine(fixture.Root, "missing-server"), fixture.ModelPath, 8080, 4096));
        Assert.Throws<FileNotFoundException>(() =>
            LlamaCppServerProcess.CreateStartInfo(
                fixture.ExecutablePath, Path.Combine(fixture.Root, "missing.gguf"), 8080, 4096));
    }

    [Fact]
    public void StartInfoRejectsNonGgufModel()
    {
        using var fixture = new TemporaryFiles();
        var otherModel = Path.Combine(fixture.Root, "model.bin");
        File.WriteAllText(otherModel, "test");
        Assert.Throws<ArgumentException>(() =>
            LlamaCppServerProcess.CreateStartInfo(
                fixture.ExecutablePath, otherModel, 8080, 4096));
    }

    private sealed class TemporaryFiles : IDisposable
    {
        public TemporaryFiles()
        {
            Root = Path.Combine(Path.GetTempPath(), "ultron-llama-process-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            ExecutablePath = Path.Combine(Root, "llama-server.exe");
            ModelPath = Path.Combine(Root, "test-model.gguf");
            File.WriteAllText(ExecutablePath, "test executable placeholder");
            File.WriteAllText(ModelPath, "test model placeholder");
        }

        public string Root { get; }
        public string ExecutablePath { get; }
        public string ModelPath { get; }

        public void Dispose()
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
    }
}
