using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ultron.Domain.Agents;
using Ultron.Domain.Tasks;

namespace Ultron.Application.Ports
{
    public interface IClock { DateTimeOffset UtcNow { get; } }

    /// <summary>
    /// Atomic persistence boundary for task state and its corresponding audit event.
    /// Implementations must commit both records in one durable transaction or neither.
    /// </summary>
    public interface ITaskEventStore
    {
        Task<WorkItem?> GetAsync(Guid taskId, CancellationToken cancellationToken);
        Task<IReadOnlyList<WorkItem>> ListRecoverableAsync(int limit, CancellationToken cancellationToken);
        Task SaveAndAppendAsync(WorkItem task, ApplicationEvent item, CancellationToken cancellationToken);
        Task<IReadOnlyList<ApplicationEvent>> ReadAfterAsync(long sequence, int limit, CancellationToken cancellationToken);
    }

    public interface ITaskRepository
    {
        Task<WorkItem?> GetAsync(Guid taskId, CancellationToken cancellationToken);
        Task SaveAsync(WorkItem task, CancellationToken cancellationToken);
    }

    public interface IEventJournal
    {
        Task AppendAsync(ApplicationEvent item, CancellationToken cancellationToken);
        Task<IReadOnlyList<ApplicationEvent>> ReadAfterAsync(long sequence, int limit, CancellationToken cancellationToken);
    }

    public interface IInferenceGateway
    {
        Task<InferenceResult> GenerateAsync(InferenceInput input, CancellationToken cancellationToken);
    }

    public interface IToolAuthorizationService
    {
        Task<ToolAuthorizationDecision> AuthorizeAsync(ToolAuthorizationRequest request, CancellationToken cancellationToken);
    }

    /// <summary>Only the authorized execution gateway should call a concrete tool adapter.</summary>
    public interface IToolInvoker
    {
        Task<string> InvokeAsync(AuthorizedToolInvocation invocation, CancellationToken cancellationToken);
    }

    public enum WorkspaceFileOperation { ReadText, WriteText }

    /// <summary>Typed file arguments. Paths are never accepted inside free-form tool input.</summary>
    public sealed class WorkspaceFileArguments
    {
        public WorkspaceFileOperation Operation { get; }
        public string RelativePath { get; }
        public string? Contents { get; }

        public WorkspaceFileArguments(WorkspaceFileOperation operation, string relativePath, string? contents = null)
        {
            if (!Enum.IsDefined(typeof(WorkspaceFileOperation), operation)) throw new ArgumentOutOfRangeException(nameof(operation));
            if (string.IsNullOrWhiteSpace(relativePath)) throw new ArgumentException("A workspace-relative path is required.", nameof(relativePath));
            if (operation == WorkspaceFileOperation.WriteText && contents == null) throw new ArgumentNullException(nameof(contents));
            if (operation == WorkspaceFileOperation.ReadText && contents != null) throw new ArgumentException("Read operations cannot carry file contents.", nameof(contents));
            Operation = operation;
            RelativePath = relativePath.Trim();
            Contents = contents;
        }
    }

    public sealed class ToolInvocationRequest
    {
        public ToolAuthorizationRequest Authorization { get; }
        public string Input { get; }
        public WorkspaceFileArguments? WorkspaceFile { get; }

        public ToolInvocationRequest(ToolAuthorizationRequest authorization, string input)
        {
            Authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
            if (IsWorkspaceFileTool(authorization.ToolId))
                throw new ArgumentException("File tools require typed WorkspaceFileArguments; free-form input is not accepted.", nameof(input));
            Input = input ?? string.Empty;
        }

        public ToolInvocationRequest(ToolAuthorizationRequest authorization, WorkspaceFileArguments workspaceFile)
        {
            Authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
            WorkspaceFile = workspaceFile ?? throw new ArgumentNullException(nameof(workspaceFile));
            var expectedTool = workspaceFile.Operation == WorkspaceFileOperation.ReadText ? "file.read" : "file.write";
            var expectedRisk = workspaceFile.Operation == WorkspaceFileOperation.ReadText ? ToolRiskLevel.ReadOnly : ToolRiskLevel.WorkspaceWrite;
            if (!string.Equals(authorization.ToolId, expectedTool, StringComparison.Ordinal))
                throw new ArgumentException("The tool ID does not match the typed file operation.", nameof(authorization));
            if (authorization.RiskLevel != expectedRisk)
                throw new ArgumentException("The risk level does not match the typed file operation.", nameof(authorization));
            if (string.IsNullOrWhiteSpace(authorization.TargetPath) ||
                !string.Equals(authorization.TargetPath, workspaceFile.RelativePath, StringComparison.Ordinal))
                throw new ArgumentException("The authorization target must exactly match the typed workspace path.", nameof(authorization));
            Input = string.Empty;
        }

        private static bool IsWorkspaceFileTool(string toolId) =>
            string.Equals(toolId, "file.read", StringComparison.Ordinal) ||
            string.Equals(toolId, "file.write", StringComparison.Ordinal);
    }

    /// <summary>Adapter-facing request; filesystem adapters must use ResolvedTargetPath.</summary>
    public sealed class AuthorizedToolInvocation
    {
        public string AgentId { get; }
        public string ToolId { get; }
        public ToolRiskLevel RiskLevel { get; }
        public string? ResolvedTargetPath { get; }
        public string Input { get; }
        public WorkspaceFileArguments? WorkspaceFile { get; }

        internal AuthorizedToolInvocation(string agentId, string toolId, ToolRiskLevel riskLevel, string? resolvedTargetPath, string input, WorkspaceFileArguments? workspaceFile = null)
        {
            AgentId = agentId;
            ToolId = toolId;
            RiskLevel = riskLevel;
            ResolvedTargetPath = resolvedTargetPath;
            Input = input;
            WorkspaceFile = workspaceFile;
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

    public interface IAgentCapabilityDirectory
    {
        Task<AgentDescriptor?> FindAsync(string agentId, CancellationToken cancellationToken);
    }

    public interface IToolApprovalLedger
    {
        Task<bool> IsApprovedAsync(ToolAuthorizationRequest request, CancellationToken cancellationToken);
    }

    public interface IWorkspaceBoundary
    {
        string ResolvePath(string relativePath);
    }

    public interface IWorkspaceFileAccess
    {
        Task<string> ReadTextAsync(string relativePath, CancellationToken cancellationToken);
        Task WriteTextAsync(string relativePath, string contents, CancellationToken cancellationToken);
    }

    public interface IWorkItemExecutor
    {
        Task<WorkItemExecutionResult> ExecuteAsync(WorkItem task, CancellationToken cancellationToken);
    }

    public sealed class WorkItemExecutionResult
    {
        public bool Succeeded { get; }
        public string Summary { get; }
        public string? FailureReason { get; }
        public WorkItemExecutionResult(bool succeeded, string summary, string? failureReason = null)
        {
            if (succeeded && string.IsNullOrWhiteSpace(summary))
                throw new ArgumentException("Successful execution requires a non-empty result summary.", nameof(summary));
            Succeeded = succeeded;
            Summary = (summary ?? string.Empty).Trim();
            FailureReason = failureReason;
        }
    }

    public enum ToolRiskLevel { ReadOnly, WorkspaceWrite, ExternalNetwork, SoftwareInstallation, Destructive }

    public sealed class ToolAuthorizationRequest
    {
        public string AgentId { get; }
        public string ToolId { get; }
        public ToolRiskLevel RiskLevel { get; }
        public string? TargetPath { get; }
        public ToolAuthorizationRequest(string agentId, string toolId, ToolRiskLevel riskLevel, string? targetPath)
        {
            if (string.IsNullOrWhiteSpace(agentId)) throw new ArgumentException("Agent ID is required.", nameof(agentId));
            if (string.IsNullOrWhiteSpace(toolId)) throw new ArgumentException("Tool ID is required.", nameof(toolId));
            AgentId = agentId.Trim(); ToolId = toolId.Trim(); RiskLevel = riskLevel; TargetPath = targetPath;
        }
    }

    public sealed class ToolAuthorizationDecision
    {
        public bool IsAllowed { get; }
        public bool RequiresHumanApproval { get; }
        public string Reason { get; }
        public ToolAuthorizationDecision(bool isAllowed, bool requiresHumanApproval, string reason)
        { IsAllowed = isAllowed; RequiresHumanApproval = requiresHumanApproval; Reason = reason ?? string.Empty; }
        public static ToolAuthorizationDecision Deny(string reason) => new ToolAuthorizationDecision(false, false, reason);
        public static ToolAuthorizationDecision ApprovalRequired(string reason) => new ToolAuthorizationDecision(false, true, reason);
        public static ToolAuthorizationDecision Allow() => new ToolAuthorizationDecision(true, false, "Authorized by current policy.");
    }

    public sealed class ApplicationEvent
    {
        public long Sequence { get; }
        public Guid EventId { get; }
        public string EventType { get; }
        public DateTimeOffset OccurredAt { get; }
        public string PayloadJson { get; }
        public ApplicationEvent(long sequence, Guid eventId, string eventType, DateTimeOffset occurredAt, string payloadJson)
        {
            if (sequence < 0) throw new ArgumentOutOfRangeException(nameof(sequence));
            if (eventId == Guid.Empty) throw new ArgumentException("Event ID is required.", nameof(eventId));
            if (string.IsNullOrWhiteSpace(eventType)) throw new ArgumentException("Event type is required.", nameof(eventType));
            if (string.IsNullOrWhiteSpace(payloadJson)) throw new ArgumentException("Event payload is required.", nameof(payloadJson));
            Sequence = sequence; EventId = eventId; EventType = eventType.Trim(); OccurredAt = occurredAt; PayloadJson = payloadJson;
        }
    }

    public sealed class InferenceInput
    {
        public string AgentId { get; }
        public string SystemPrompt { get; }
        public string UserPrompt { get; }
        public int MaxOutputTokens { get; }
        public InferenceInput(string agentId, string systemPrompt, string userPrompt, int maxOutputTokens)
        {
            if (string.IsNullOrWhiteSpace(agentId)) throw new ArgumentException("Agent ID is required.", nameof(agentId));
            if (string.IsNullOrWhiteSpace(systemPrompt)) throw new ArgumentException("System prompt is required.", nameof(systemPrompt));
            if (string.IsNullOrWhiteSpace(userPrompt)) throw new ArgumentException("User prompt is required.", nameof(userPrompt));
            if (maxOutputTokens < 1 || maxOutputTokens > 8192) throw new ArgumentOutOfRangeException(nameof(maxOutputTokens));
            AgentId = agentId; SystemPrompt = systemPrompt; UserPrompt = userPrompt; MaxOutputTokens = maxOutputTokens;
        }
    }

    public sealed class InferenceResult
    {
        public string Text { get; }
        public string ModelId { get; }
        public InferenceResult(string text, string modelId) { Text = text ?? string.Empty; ModelId = modelId ?? string.Empty; }
    }
}