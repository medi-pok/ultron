using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Ultron.Inference.LlamaCpp;

/// <summary>
/// Starts and supervises an already-installed llama.cpp server for a user-provided
/// local GGUF model. The child is bound to IPv4 loopback and is stopped on disposal.
/// This component never downloads executables or model weights.
/// </summary>
public sealed class LlamaCppServerProcess : IDisposable, IAsyncDisposable
{
    private readonly Process _process;
    private bool _disposed;

    private LlamaCppServerProcess(Process process, Uri baseUri)
    {
        _process = process;
        BaseUri = baseUri;
    }

    public Uri BaseUri { get; }

    public bool IsRunning
    {
        get
        {
            ThrowIfDisposed();
            return !_process.HasExited;
        }
    }

    public static async Task<LlamaCppServerProcess> StartAsync(
        string executablePath,
        string modelPath,
        int port = 8080,
        int contextSize = 4096,
        TimeSpan? startupTimeout = null,
        CancellationToken cancellationToken = default)
    {
        var startInfo = CreateStartInfo(executablePath, modelPath, port, contextSize);
        var timeout = startupTimeout ?? TimeSpan.FromSeconds(30);
        if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromMinutes(2))
            throw new ArgumentOutOfRangeException(nameof(startupTimeout));

        cancellationToken.ThrowIfCancellationRequested();

        EnsurePortAvailable(port);
        var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
                throw new InvalidOperationException("The local llama.cpp server process could not be started.");

            var baseUri = new Uri("http://127.0.0.1:" + port + "/");
            using var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                UseProxy = false
            };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(1) };
            var healthUri = new Uri(baseUri, "health");
            var timer = Stopwatch.StartNew();

            while (timer.Elapsed < timeout)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (process.HasExited)
                    throw new InvalidOperationException(
                        "The local llama.cpp server exited before becoming healthy (exit code "
                        + process.ExitCode + ").");

                try
                {
                    using var response = await client.GetAsync(healthUri, cancellationToken)
                        .ConfigureAwait(false);
                    if (response.IsSuccessStatusCode)
                        return new LlamaCppServerProcess(process, baseUri);
                }
                catch (HttpRequestException)
                {
                    // The server may still be binding its loopback listener.
                }
                catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    // A single health probe timed out; keep the overall startup deadline.
                }

                await Task.Delay(TimeSpan.FromMilliseconds(200), cancellationToken)
                    .ConfigureAwait(false);
            }

            throw new TimeoutException("The local llama.cpp server did not become healthy before the startup deadline.");
        }
        catch
        {
            StopProcess(process);
            process.Dispose();
            throw;
        }
    }

    internal static ProcessStartInfo CreateStartInfo(
        string executablePath,
        string modelPath,
        int port,
        int contextSize)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            throw new ArgumentException("A local llama.cpp server executable path is required.", nameof(executablePath));
        if (string.IsNullOrWhiteSpace(modelPath))
            throw new ArgumentException("A local GGUF model path is required.", nameof(modelPath));
        if (port is < 1024 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "The local server port must be between 1024 and 65535.");
        if (contextSize is < 256 or > 131072)
            throw new ArgumentOutOfRangeException(nameof(contextSize), "Context size must be between 256 and 131072.");

        var executable = Path.GetFullPath(executablePath);
        var model = Path.GetFullPath(modelPath);
        if (!File.Exists(executable))
            throw new FileNotFoundException("The configured local llama.cpp executable was not found.", executable);
        if (!File.Exists(model))
            throw new FileNotFoundException("The configured local GGUF model was not found.", model);
        if (!string.Equals(Path.GetExtension(model), ".gguf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The configured model file must use the .gguf extension.", nameof(modelPath));

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = Path.GetDirectoryName(executable) ?? Environment.CurrentDirectory,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("--model");
        startInfo.ArgumentList.Add(model);
        startInfo.ArgumentList.Add("--host");
        startInfo.ArgumentList.Add("127.0.0.1");
        startInfo.ArgumentList.Add("--port");
        startInfo.ArgumentList.Add(port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add("--ctx-size");
        startInfo.ArgumentList.Add(contextSize.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return startInfo;
    }

    internal static void EnsurePortAvailable(int port)
    {
        if (port is < 1024 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port));

        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Server.ExclusiveAddressUse = true;
            listener.Start();
            listener.Stop();
        }
        catch (SocketException exception)
        {
            throw new InvalidOperationException(
                "The configured local llama.cpp port is already in use. Choose a free loopback port.",
                exception);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        StopProcess(_process);
        _process.Dispose();
        _disposed = true;
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(LlamaCppServerProcess));
    }

    private static void StopProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit();
            }
        }
        catch (InvalidOperationException)
        {
            // The child exited between the state check and termination.
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // The operating system already ended or denied access to the child.
        }
    }
}
