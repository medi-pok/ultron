namespace Ultron.Core.Policies;

public sealed record AutonomyPolicy
{
    public bool AllowAutomaticPlanning { get; init; } = true;
    public bool AllowAutomaticDelegation { get; init; } = true;
    public bool AllowApprovedWorkspaceWrites { get; init; } = true;
    public bool RequireApprovalForExternalNetwork { get; init; } = true;
    public bool RequireApprovalForSoftwareInstallation { get; init; } = true;
    public bool RequireApprovalForDestructiveFileOperations { get; init; } = true;
    public bool AllowUnrestrictedShell { get; init; } = false;
    public int MaxRetriesPerTask { get; init; } = 2;
    public int MaxDelegationDepth { get; init; } = 3;
    public int MaxDelegatedTasksPerTask { get; init; } = 5;
    public int MaxActiveTasks { get; init; } = 2;
}
