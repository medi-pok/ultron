using System;
using System.Threading;
using System.Threading.Tasks;
using Ultron.Core.AI;

namespace Ultron.Inference.LlamaCpp;

/// <summary>
/// Owns the local llama.cpp child process and its loopback inference adapter.
/// The executable and GGUF model must already exist on the user's machine.
/// </summary>
public sealed class ManagedLlamaCppInferenceProvider : IInferenceProvider, IDisposable
{
    private readonly string _executablePath;
    private readonly string _modelPath;
    private readonly int _port;
    private readonly int _contextSize;
    private readonly TimeSpan _startupTimeout;
    private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
    private LlamaCppServerProcess? _process;
    private LlamaCppServerProvider? _provider;
    private int _disposeState;

    public ManagedLlamaCppInferenceProvider(
        string executablePath,
        string modelPath,
        int port = 8080,
        int contextSize = 4096,
        TimeSpan? startupTimeout = null)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            throw new ArgumentException("A local llama.cpp executable path is required.", nameof(executablePath));
        if (string.IsNullOrWhiteSpace(modelPath))
            throw new ArgumentException("A local GGUF model path is required.", nameof(modelPath));
        _executablePath = executablePath;
        _modelPath = modelPath;
        _port = port;
        _contextSize = contextSize;
        _startupTimeout = startupTimeout ?? TimeSpan.FromSeconds(45);
    }

    public string ProviderId => "llama.cpp-managed-local";

    public bool IsRunning => Volatile.Read(ref _disposeState) == 0 && _process != null && _process.IsRunning;

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            if (_provider != null)
                return;

            var process = await LlamaCppServerProcess.StartAsync(
                _executablePath,
                _modelPath,
                _port,
                _contextSize,
                _startupTimeout,
                cancellationToken).ConfigureAwait(false);

            try
            {
                var provider = new LlamaCppServerProvider(
                    process.BaseUri,
                    System.IO.Path.GetFileNameWithoutExtension(_modelPath));
                _process = process;
                _provider = provider;
            }
            catch
            {
                process.Dispose();
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<InferenceResponse> GenerateAsync(
        InferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        await StartAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            var provider = _provider;
            if (provider == null)
                throw new InvalidOperationException("The local inference server did not initialize.");
            return await provider.GenerateAsync(request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0)
            return;

        _gate.Wait();
        try
        {
            _provider?.Dispose();
            _process?.Dispose();
            _provider = null;
            _process = null;
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposeState) != 0)
            throw new ObjectDisposedException(nameof(ManagedLlamaCppInferenceProvider));
    }
}
