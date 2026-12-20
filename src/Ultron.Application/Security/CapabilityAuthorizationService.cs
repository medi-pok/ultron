using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ultron.Application.Ports;

namespace Ultron.Application.Security
{
    /// <summary>Execution-time capability gate. Unknown agents/tools and unapproved elevated actions are denied.</summary>
    public sealed class CapabilityAuthorizationService : IToolAuthorizationService
    {
        private readonly IAgentCapabilityDirectory _agents;
        private readonly IToolApprovalLedger _approvals;
        private readonly IWorkspaceBoundary _workspace;

        public CapabilityAuthorizationService(IAgentCapabilityDirectory agents, IToolApprovalLedger approvals, IWorkspaceBoundary workspace)
        {
            _agents = agents ?? throw new ArgumentNullException(nameof(agents));
            _approvals = approvals ?? throw new ArgumentNullException(nameof(approvals));
            _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        }

        public async Task<ToolAuthorizationDecision> AuthorizeAsync(ToolAuthorizationRequest request, CancellationToken cancellationToken)
        {
            if (request == null) return ToolAuthorizationDecision.Deny("Missing authorization request.");
            if (!Enum.IsDefined(typeof(ToolRiskLevel), request.RiskLevel))
                return ToolAuthorizationDecision.Deny("Unknown risk level.");

            var agent = await _agents.FindAsync(request.AgentId, cancellationToken).ConfigureAwait(false);
            if (agent == null) return ToolAuthorizationDecision.Deny("Unknown agent.");
            if (!agent.AllowedToolIds.Any(id => string.Equals(id, request.ToolId, StringComparison.Ordinal)))
                return ToolAuthorizationDecision.Deny("Tool is not in this agent's explicit capability allow-list.");

            // File operations have explicit, non-optional targets and fixed risk classes.
            var isFileRead = string.Equals(request.ToolId, "file.read", StringComparison.Ordinal);
            var isFileWrite = string.Equals(request.ToolId, "file.write", StringComparison.Ordinal);
            if (isFileRead || isFileWrite)
            {
                if (string.IsNullOrWhiteSpace(request.TargetPath))
                    return ToolAuthorizationDecision.Deny("Workspace file operations require an explicit target path.");
                if (isFileRead && request.RiskLevel != ToolRiskLevel.ReadOnly)
                    return ToolAuthorizationDecision.Deny("File reads must use the read-only risk class.");
                if (isFileWrite && request.RiskLevel != ToolRiskLevel.WorkspaceWrite)
                    return ToolAuthorizationDecision.Deny("File writes must use the workspace-write risk class.");
            }
            if (request.RiskLevel == ToolRiskLevel.WorkspaceWrite && string.IsNullOrWhiteSpace(request.TargetPath))
                return ToolAuthorizationDecision.Deny("Workspace writes require a target path.");

            if (request.RiskLevel == ToolRiskLevel.ReadOnly || request.RiskLevel == ToolRiskLevel.WorkspaceWrite)
            {
                if (!string.IsNullOrWhiteSpace(request.TargetPath))
                {
                    try { _workspace.ResolvePath(request.TargetPath); }
                    catch (Exception ex) when (ex is ArgumentException || ex is UnauthorizedAccessException || ex is IOException)
                    {
                        return ToolAuthorizationDecision.Deny("Workspace boundary rejected the target.");
                    }
                }
            }
            else if (!string.IsNullOrWhiteSpace(request.TargetPath))
            {
                return ToolAuthorizationDecision.Deny("Target paths are only accepted for workspace-scoped operations.");
            }

            if (request.RiskLevel == ToolRiskLevel.ReadOnly) return ToolAuthorizationDecision.Allow();

            var approved = await _approvals.IsApprovedAsync(request, cancellationToken).ConfigureAwait(false);
            return approved
                ? ToolAuthorizationDecision.Allow()
                : ToolAuthorizationDecision.ApprovalRequired("This action requires a current, matching human approval.");
        }
    }
}
