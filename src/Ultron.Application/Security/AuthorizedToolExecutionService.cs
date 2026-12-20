using System;
using System.Threading;
using System.Threading.Tasks;
using Ultron.Application.Ports;

namespace Ultron.Application.Security
{
    /// <summary>
    /// Central execution gateway. Tool adapters are invoked only after an execution-time
    /// capability decision; workspace targets are canonicalized again immediately before dispatch.
    /// </summary>
    public sealed class AuthorizedToolExecutionService
    {
        private readonly IToolAuthorizationService _authorization;
        private readonly IWorkspaceBoundary _workspace;
        private readonly IToolInvoker _invoker;

        public AuthorizedToolExecutionService(
            IToolAuthorizationService authorization,
            IWorkspaceBoundary workspace,
            IToolInvoker invoker)
        {
            _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
            _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
            _invoker = invoker ?? throw new ArgumentNullException(nameof(invoker));
        }

        public async Task<ToolExecutionResult> ExecuteAsync(ToolInvocationRequest request, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            var decision = await _authorization.AuthorizeAsync(request.Authorization, cancellationToken).ConfigureAwait(false);
            if (!decision.IsAllowed)
                return new ToolExecutionResult(false, decision.RequiresHumanApproval, null, decision.Reason);

            string? resolvedPath = null;
            if (!string.IsNullOrWhiteSpace(request.Authorization.TargetPath))
            {
                try
                {
                    resolvedPath = _workspace.ResolvePath(request.Authorization.TargetPath);
                }
                catch (Exception exception) when (
                    exception is ArgumentException ||
                    exception is UnauthorizedAccessException ||
                    exception is System.IO.IOException)
                {
                    return new ToolExecutionResult(false, false, null, "Workspace boundary rejected the target.");
                }
            }

            var invocation = new AuthorizedToolInvocation(
                request.Authorization.AgentId,
                request.Authorization.ToolId,
                request.Authorization.RiskLevel,
                resolvedPath,
                request.Input);
            var output = await _invoker.InvokeAsync(invocation, cancellationToken).ConfigureAwait(false);
            return new ToolExecutionResult(true, false, output, "Tool executed after authorization.");
        }
    }

    public sealed class ToolInvocationRequest
    {
        public ToolAuthorizationRequest Authorization { get; }
        public string Input { get; }

        public ToolInvocationRequest(ToolAuthorizationRequest authorization, string input)
        {
            Authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
            Input = input ?? string.Empty;
        }
    }

    /// <summary>
    /// Adapter-facing request. Filesystem adapters must use ResolvedTargetPath and must
    /// not accept an alternate path from untrusted tool input.
    /// </summary>
    public sealed class AuthorizedToolInvocation
    {
        public string AgentId { get; }
        public string ToolId { get; }
        public ToolRiskLevel RiskLevel { get; }
        public string? ResolvedTargetPath { get; }
        public string Input { get; }

        public AuthorizedToolInvocation(string agentId, string toolId, ToolRiskLevel riskLevel, string? resolvedTargetPath, string input)
        {
            AgentId = agentId;
            ToolId = toolId;
            RiskLevel = riskLevel;
            ResolvedTargetPath = resolvedTargetPath;
            Input = input;
        }
    }

    public sealed class ToolExecutionResult
    {
        public bool Executed { get; }
        public bool RequiresHumanApproval { get; }
        public string? Output { get; }
        public string Reason { get; }

        public ToolExecutionResult(bool executed, bool requiresHumanApproval, string? output, string reason)
        {
            Executed = executed;
            RequiresHumanApproval = requiresHumanApproval;
            Output = output;
            Reason = reason ?? string.Empty;
        }
    }
}
