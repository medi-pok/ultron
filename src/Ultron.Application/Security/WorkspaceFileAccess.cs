using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Ultron.Application.Ports;

namespace Ultron.Application.Security
{
    /// <summary>
    /// Concrete text-file adapter that resolves every read/write beneath the configured
    /// workspace and revalidates after creating parent directories.
    /// </summary>
    public sealed class WorkspaceFileAccess : IWorkspaceFileAccess
    {
        private readonly IWorkspaceBoundary _boundary;

        public WorkspaceFileAccess(IWorkspaceBoundary boundary)
        {
            _boundary = boundary ?? throw new ArgumentNullException(nameof(boundary));
        }

        public async Task<string> ReadTextAsync(string relativePath, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fullPath = _boundary.ResolvePath(relativePath);
            return await File.ReadAllTextAsync(fullPath, cancellationToken).ConfigureAwait(false);
        }

        public async Task WriteTextAsync(string relativePath, string contents, CancellationToken cancellationToken)
        {
            if (contents == null) throw new ArgumentNullException(nameof(contents));
            cancellationToken.ThrowIfCancellationRequested();

            var fullPath = _boundary.ResolvePath(relativePath);
            var directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            // Re-resolve after directory creation so newly introduced links are rejected.
            fullPath = _boundary.ResolvePath(relativePath);
            await File.WriteAllTextAsync(fullPath, contents, cancellationToken).ConfigureAwait(false);
        }
    }
}
