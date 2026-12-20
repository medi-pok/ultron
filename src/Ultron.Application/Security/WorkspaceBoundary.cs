using System;
using System.IO;
using System.Runtime.InteropServices;
using Ultron.Application.Ports;

namespace Ultron.Application.Security
{
    /// <summary>
    /// Resolves relative paths beneath one configured workspace. Existing reparse-point
    /// components, including dangling links where the platform reports their attributes,
    /// are rejected. Filesystem adapters must resolve immediately before each operation.
    /// </summary>
    public sealed class WorkspaceBoundary : IWorkspaceBoundary
    {
        private readonly string _root;
        private readonly string _prefix;
        private readonly StringComparison _comparison;

        public WorkspaceBoundary(string workspaceRoot)
        {
            if (string.IsNullOrWhiteSpace(workspaceRoot)) throw new ArgumentException("Workspace root is required.", nameof(workspaceRoot));
            _root = Path.GetFullPath(workspaceRoot);
            Directory.CreateDirectory(_root);
            _root = Path.GetFullPath(_root);
            _prefix = _root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            _comparison = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            RejectReparsePoint(_root);
        }

        public string ResolvePath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) throw new ArgumentException("A relative workspace path is required.", nameof(relativePath));
            if (Path.IsPathRooted(relativePath)) throw new UnauthorizedAccessException("Absolute paths are not permitted.");

            var full = Path.GetFullPath(Path.Combine(_root, relativePath));
            if (!full.StartsWith(_prefix, _comparison) && !string.Equals(full, _root, _comparison))
                throw new UnauthorizedAccessException("Path escapes the configured workspace.");

            RejectExistingReparseComponents(full);
            return full;
        }

        private void RejectExistingReparseComponents(string fullPath)
        {
            if (string.Equals(fullPath, _root, _comparison)) return;
            var relative = fullPath.Substring(_prefix.Length);
            var current = _root;
            var parts = relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                current = Path.Combine(current, part);
                RejectReparsePointIfPresent(current);
            }
        }

        private static void RejectReparsePointIfPresent(string path)
        {
            try
            {
                RejectReparsePoint(path);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }

        private static void RejectReparsePoint(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new UnauthorizedAccessException("Workspace paths may not traverse symbolic links or junctions.");
        }
    }
}
