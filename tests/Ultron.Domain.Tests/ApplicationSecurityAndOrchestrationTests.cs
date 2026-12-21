using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Ultron.Application.Orchestration;
using Ultron.Application.Ports;
using Ultron.Application.Security;
using Ultron.Domain.Agents;
using Ultron.Domain.Tasks;
using Xunit;

namespace Ultron.Domain.Tests
{
    public sealed class ApplicationSecurityAndOrchestrationTests
    {
        [Fact]
        public async Task ReadOnlyToolCannotTargetOutsideWorkspace()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var boundary = new WorkspaceBoundary(root);
            var authorization = CreateAuthorization(boundary, "agent-a", "file.read");

            var decision = await authorization.AuthorizeAsync(
                new ToolAuthorizationRequest("agent-a", "file.read", ToolRiskLevel.ReadOnly, "../outside.txt"),
                CancellationToken.None);

            Assert.False(decision.IsAllowed);
            Assert.False(decision.RequiresHumanApproval);
        }

        [Fact]
        public async Task ReadOnlyToolWithWorkspacePathIsAllowed()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var boundary = new WorkspaceBoundary(root);
            var authorization = CreateAuthorization(boundary, "agent-a", "file.read");

            var decision = await authorization.AuthorizeAsync(
                new ToolAuthorizationRequest("agent-a", "file.read", ToolRiskLevel.ReadOnly, "notes/readme.txt"),
                CancellationToken.None);

            Assert.True(decision.IsAllowed);
        }

        [Fact]
        public async Task FileReadWithoutTargetPathIsDenied()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var authorization = CreateAuthorization(new WorkspaceBoundary(root), "agent-a", "file.read");

            var decision = await authorization.AuthorizeAsync(
                new ToolAuthorizationRequest("agent-a", "file.read", ToolRiskLevel.ReadOnly, null),
                CancellationToken.None);

            Assert.False(decision.IsAllowed);
        }

        [Fact]
        public void FileToolsRejectFreeFormInput()
        {
            var authorization = new ToolAuthorizationRequest(
                "agent-a", "file.read", ToolRiskLevel.ReadOnly, "notes/readme.txt");

            Assert.Throws<ArgumentException>(() =>
                new ToolInvocationRequest(authorization, "path=../../outside.txt"));
        }

        [Fact]
        public async Task ToolNotInAgentAllowListIsDenied()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var authorization = CreateAuthorization(new WorkspaceBoundary(root), "agent-a", "file.read");

            var decision = await authorization.AuthorizeAsync(
                new ToolAuthorizationRequest("agent-a", "shell.run", ToolRiskLevel.ReadOnly, null),
                CancellationToken.None);

            Assert.False(decision.IsAllowed);
        }

        [Fact]
        public async Task WorkspaceWriteRequiresHumanApprovalAfterCapabilityCheck()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var authorization = CreateAuthorization(new WorkspaceBoundary(root), "agent-a", "file.write");

            var decision = await authorization.AuthorizeAsync(
                new ToolAuthorizationRequest("agent-a", "file.write", ToolRiskLevel.WorkspaceWrite, "output.txt"),
                CancellationToken.None);

            Assert.False(decision.IsAllowed);
            Assert.True(decision.RequiresHumanApproval);
        }

        [Fact]
        public void WorkspaceBoundaryRejectsTraversalAndAbsolutePaths()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var boundary = new WorkspaceBoundary(root);

            Assert.Throws<UnauthorizedAccessException>(() => boundary.ResolvePath("../outside.txt"));
            Assert.Throws<UnauthorizedAccessException>(() => boundary.ResolvePath(Path.GetFullPath(Path.Combine(root, "..", "outside.txt"))));
        }

        [Fact]
        public void WorkspaceBoundaryRejectsDirectoryAndFileSymbolicLinks()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var outside = Path.Combine(Path.GetTempPath(), "ultron-outside-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(outside);
            var outsideFile = Path.Combine(outside, "secret.txt");
            File.WriteAllText(outsideFile, "outside");
            var boundary = new WorkspaceBoundary(root);

            Directory.CreateSymbolicLink(Path.Combine(root, "linked-directory"), outside);
            File.CreateSymbolicLink(Path.Combine(root, "linked-file.txt"), outsideFile);

            Assert.Throws<UnauthorizedAccessException>(() => boundary.ResolvePath("linked-directory/secret.txt"));
            Assert.Throws<UnauthorizedAccessException>(() => boundary.ResolvePath("linked-file.txt"));
        }

        [Fact]
        public async Task WorkspaceFileAccessReadsAndWritesInsideWorkspace()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var access = new WorkspaceFileAccess(new WorkspaceBoundary(root));

            await access.WriteTextAsync("notes/readme.txt", "workspace-only", CancellationToken.None);
            var content = await access.ReadTextAsync("notes/readme.txt", CancellationToken.None);

            Assert.Equal("workspace-only", content);
        }

        [Fact]
        public async Task WorkspaceFileAccessRejectsOutOfBoundaryWritesAndReads()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var access = new WorkspaceFileAccess(new WorkspaceBoundary(root));

            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => access.WriteTextAsync("../outside.txt", "blocked", CancellationToken.None));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => access.ReadTextAsync("../outside.txt", CancellationToken.None));
        }

        [Fact]
        public async Task ExecutionGatewayNeverInvokesToolWhenCapabilityIsDenied()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var boundary = new WorkspaceBoundary(root);
            var authorization = CreateAuthorization(boundary, "agent-a", "file.read");
            var invoker = new FakeToolInvoker();
            var gateway = new AuthorizedToolExecutionService(authorization, boundary, invoker);

            var result = await gateway.ExecuteAsync(
                new ToolInvocationRequest(
                    new ToolAuthorizationRequest("agent-a", "shell.run", ToolRiskLevel.ReadOnly, null),
                    "untrusted arguments"),
                CancellationToken.None);

            Assert.False(result.Executed);
            Assert.False(invoker.WasInvoked);
        }

        [Fact]
        public async Task ExecutionGatewayPassesCanonicalWorkspacePathToToolAdapter()
        {
            var root = Path.Combine(Path.GetTempPath(), "ultron-workspace-" + Guid.NewGuid().ToString("N"));
            var boundary = new WorkspaceBoundary(root);
            var authorization = CreateAuthorization(boundary, "agent-a", "file.read");
            var invoker = new FakeToolInvoker();
            var gateway = new AuthorizedToolExecutionService(authorization, boundary, invoker);

            var result = await gateway.ExecuteAsync(
                new ToolInvocationRequest(
                    new ToolAuthorizationRequest("agent-a", "file.read", ToolRiskLevel.ReadOnly, "notes/readme.txt"),
                    new WorkspaceFileArguments(WorkspaceFileOperation.ReadText, "notes/readme.txt")),
                CancellationToken.None);

            Assert.True(result.Executed);
            Assert.True(invoker.WasInvoked);
            Assert.Equal(boundary.ResolvePath("notes/readme.txt"), invoker.LastInvocation!.ResolvedTargetPath);
        }

        [Fact]
        public async Task AssignRejectsUnknownAgentWithoutChangingTaskOrRecordingAssignment()
        {
            var store = new FakeTaskEventStore();
            var service = new TaskOrchestrationService(
                store, CreateAgentDirectory("agent-a"),
                new ThrowingExecutor(),
                new FakeClock());

            var submitted = await service.SubmitAsync("Unassigned task", "Unknown agent regression", "operator", CancellationToken.None);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.AssignAsync(submitted.Id, "unknown-agent", CancellationToken.None));

            var stored = await store.GetAsync(submitted.Id, CancellationToken.None);
            Assert.NotNull(stored);
            Assert.Equal(WorkItemStatus.Queued, stored!.Status);
            Assert.Null(stored.AssignedAgentId);
            Assert.DoesNotContain(store.Items, item => item.EventType == "task.assigned");
        }

        [Fact]
        public async Task ConcurrentAssignmentsCannotBothWinForOneTask()
        {
            var store = new FakeTaskEventStore();
            var service = new TaskOrchestrationService(
                store, CreateAgentDirectory("agent-a"),
                new TrackingExecutor(),
                new FakeClock());
            var submitted = await service.SubmitAsync("Concurrent task", "Assignment serialization regression", "operator", CancellationToken.None);

            var results = await Task.WhenAll(
                TryAssignAsync(service, submitted.Id),
                TryAssignAsync(service, submitted.Id));

            Assert.True(results[0] ^ results[1]);
            Assert.Single(store.Items.FindAll(item => item.EventType == "task.assigned"));
            var stored = await store.GetAsync(submitted.Id, CancellationToken.None);
            Assert.NotNull(stored);
            Assert.Equal(WorkItemStatus.Assigned, stored!.Status);
        }

        [Fact]
        public async Task ExecuteRejectsAgentThatWasRemovedAfterAssignment()
        {
            var store = new FakeTaskEventStore();
            var agentDirectory = new FakeAgentDirectory(new AgentDescriptor(
                "agent-a", "Test agent", AgentRole.Engineer,
                Array.Empty<string>(), Array.Empty<string>()));
            var executor = new TrackingExecutor();
            var service = new TaskOrchestrationService(
                store, agentDirectory, executor,
                new FakeClock());

            var submitted = await service.SubmitAsync("Assigned task", "Agent removal regression", "operator", CancellationToken.None);
            await service.AssignAsync(submitted.Id, "agent-a", CancellationToken.None);
            agentDirectory.RemoveAgent();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ExecuteAsync(submitted.Id, CancellationToken.None));

            var stored = await store.GetAsync(submitted.Id, CancellationToken.None);
            Assert.NotNull(stored);
            Assert.Equal(WorkItemStatus.Assigned, stored!.Status);
            Assert.False(executor.WasInvoked);
            Assert.DoesNotContain(store.Items, item => item.EventType == "task.started");
        }

        [Fact]
        public async Task UnexpectedExecutorExceptionPersistsFailedStateAndEvent()
        {
            var store = new FakeTaskEventStore();
            var service = new TaskOrchestrationService(
                store, CreateAgentDirectory("agent-a"),
                new ThrowingExecutor(),
                new FakeClock());

            var submitted = await service.SubmitAsync("Test task", "Exercise failure handling", "operator", CancellationToken.None);
            await service.AssignAsync(submitted.Id, "agent-a", CancellationToken.None);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ExecuteAsync(submitted.Id, CancellationToken.None));

            var stored = await store.GetAsync(submitted.Id, CancellationToken.None);
            Assert.NotNull(stored);
            Assert.Equal(WorkItemStatus.Failed, stored!.Status);
            Assert.Equal(1, stored.Attempt);
            Assert.Equal("Executor threw InvalidOperationException.", stored.BlockReason);
            Assert.Contains(store.Items, item => item.EventType == "task.failed");
        }

        [Fact]
        public async Task NullExecutorResultPersistsFailedStateAndEvent()
        {
            var store = new FakeTaskEventStore();
            var service = new TaskOrchestrationService(
                store, CreateAgentDirectory("agent-a"),
                new NullResultExecutor(),
                new FakeClock());

            var submitted = await service.SubmitAsync("Null result task", "Executor contract regression", "operator", CancellationToken.None);
            await service.AssignAsync(submitted.Id, "agent-a", CancellationToken.None);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ExecuteAsync(submitted.Id, CancellationToken.None));

            var stored = await store.GetAsync(submitted.Id, CancellationToken.None);
            Assert.NotNull(stored);
            Assert.Equal(WorkItemStatus.Failed, stored!.Status);
            Assert.Equal("Executor threw InvalidOperationException.", stored.BlockReason);
            Assert.Contains(store.Items, item => item.EventType == "task.failed");
        }

        [Fact]
        public async Task LateCancellationDoesNotStrandCompletedExecutorInRunningState()
        {
            var store = new FakeTaskEventStore();
            using (var cancellation = new CancellationTokenSource())
            {
                var service = new TaskOrchestrationService(
                store, CreateAgentDirectory("agent-a"),
                    new CancellingSuccessfulExecutor(cancellation),
                new FakeClock());

                var submitted = await service.SubmitAsync("Completed task", "Cancellation race", "operator", CancellationToken.None);
                await service.AssignAsync(submitted.Id, "agent-a", CancellationToken.None);

                var final = await service.ExecuteAsync(submitted.Id, cancellation.Token);

                Assert.Equal(WorkItemStatus.Succeeded, final.Status);
                var stored = await store.GetAsync(submitted.Id, CancellationToken.None);
                Assert.NotNull(stored);
                Assert.Equal(WorkItemStatus.Succeeded, stored!.Status);
                Assert.Contains(store.Items, item => item.EventType == "task.succeeded");
            }
        }

        private static async Task<bool> TryAssignAsync(TaskOrchestrationService service, Guid taskId)
        {
            try
            {
                await service.AssignAsync(taskId, "agent-a", CancellationToken.None);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private static IAgentCapabilityDirectory CreateAgentDirectory(string agentId)
        {
            return new FakeAgentDirectory(new AgentDescriptor(
                agentId, "Test agent", AgentRole.Engineer,
                Array.Empty<string>(), Array.Empty<string>()));
        }

        private static CapabilityAuthorizationService CreateAuthorization(
            IWorkspaceBoundary boundary, string agentId, string allowedTool)
        {
            var descriptor = new AgentDescriptor(
                agentId, "Test agent", AgentRole.Engineer,
                Array.Empty<string>(), new[] { allowedTool });
            return new CapabilityAuthorizationService(
                new FakeAgentDirectory(descriptor),
                new FakeApprovalLedger(),
                boundary);
        }

        private sealed class FakeAgentDirectory : IAgentCapabilityDirectory
        {
            private AgentDescriptor? _agent;
            public FakeAgentDirectory(AgentDescriptor agent) { _agent = agent; }
            public void RemoveAgent() { _agent = null; }
            public Task<AgentDescriptor?> FindAsync(string agentId, CancellationToken cancellationToken)
                => Task.FromResult(_agent != null && string.Equals(agentId, _agent.Id, StringComparison.Ordinal) ? _agent : null);
        }

        private sealed class FakeApprovalLedger : IToolApprovalLedger
        {
            public Task<bool> IsApprovedAsync(ToolAuthorizationRequest request, CancellationToken cancellationToken)
                => Task.FromResult(false);
        }

        private sealed class BarrierTaskRepository : ITaskRepository
        {
            private readonly Dictionary<Guid, WorkItem> _items = new Dictionary<Guid, WorkItem>();
            private readonly object _sync = new object();
            private readonly TaskCompletionSource<bool> _initialReads = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private int _readCount;

            public async Task<WorkItem?> GetAsync(Guid taskId, CancellationToken cancellationToken)
            {
                var read = Interlocked.Increment(ref _readCount);
                if (read <= 2)
                {
                    if (read == 2) _initialReads.TrySetResult(true);
                    await _initialReads.Task.ConfigureAwait(false);
                }
                lock (_sync)
                {
                    _items.TryGetValue(taskId, out var item);
                    return item;
                }
            }

            public Task SaveAsync(WorkItem task, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                lock (_sync) _items[task.Id] = task;
                return Task.CompletedTask;
            }
        }

        private sealed class FakeTaskRepository : ITaskRepository
        {
            private readonly Dictionary<Guid, WorkItem> _items = new Dictionary<Guid, WorkItem>();
            public Task<WorkItem?> GetAsync(Guid taskId, CancellationToken cancellationToken)
            {
                _items.TryGetValue(taskId, out var item);
                return Task.FromResult(item);
            }
            public Task SaveAsync(WorkItem task, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _items[task.Id] = task;
                return Task.CompletedTask;
            }
        }

        private sealed class FakeEventJournal : IEventJournal
        {
            public List<ApplicationEvent> Items { get; } = new List<ApplicationEvent>();
            public Task AppendAsync(ApplicationEvent item, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Items.Add(item);
                return Task.CompletedTask;
            }
            public Task<IReadOnlyList<ApplicationEvent>> ReadAfterAsync(long sequence, int limit, CancellationToken cancellationToken)
                => Task.FromResult((IReadOnlyList<ApplicationEvent>)Items.AsReadOnly());
        }

        private sealed class FakeTaskEventStore : ITaskEventStore
        {
            private readonly Dictionary<Guid, WorkItem> _items = new Dictionary<Guid, WorkItem>();
            private readonly object _sync = new object();

            public List<ApplicationEvent> Items { get; } = new List<ApplicationEvent>();

            public Task<WorkItem?> GetAsync(Guid taskId, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                lock (_sync)
                {
                    _items.TryGetValue(taskId, out var item);
                    return Task.FromResult(item);
                }
            }

            public Task SaveAndAppendAsync(WorkItem task, ApplicationEvent item, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                lock (_sync)
                {
                    _items[task.Id] = task;
                    Items.Add(item);
                }
                return Task.CompletedTask;
            }

            public Task<IReadOnlyList<ApplicationEvent>> ReadAfterAsync(long sequence, int limit, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                lock (_sync)
                    return Task.FromResult((IReadOnlyList<ApplicationEvent>)Items.AsReadOnly());
            }
        }

        private sealed class FakeToolInvoker : IToolInvoker
        {
            public bool WasInvoked { get; private set; }
            public AuthorizedToolInvocation? LastInvocation { get; private set; }

            public Task<string> InvokeAsync(AuthorizedToolInvocation invocation, CancellationToken cancellationToken)
            {
                WasInvoked = true;
                LastInvocation = invocation;
                return Task.FromResult("ok");
            }
        }

        private sealed class CancellingSuccessfulExecutor : IWorkItemExecutor
        {
            private readonly CancellationTokenSource _cancellation;

            public CancellingSuccessfulExecutor(CancellationTokenSource cancellation)
            {
                _cancellation = cancellation;
            }

            public Task<WorkItemExecutionResult> ExecuteAsync(WorkItem task, CancellationToken cancellationToken)
            {
                _cancellation.Cancel();
                return Task.FromResult(new WorkItemExecutionResult(true, "completed"));
            }
        }

        private sealed class TrackingExecutor : IWorkItemExecutor
        {
            public bool WasInvoked { get; private set; }
            public Task<WorkItemExecutionResult> ExecuteAsync(WorkItem task, CancellationToken cancellationToken)
            {
                WasInvoked = true;
                return Task.FromResult(new WorkItemExecutionResult(true, "completed"));
            }
        }

        private sealed class NullResultExecutor : IWorkItemExecutor
        {
            public Task<WorkItemExecutionResult> ExecuteAsync(WorkItem task, CancellationToken cancellationToken)
                => Task.FromResult<WorkItemExecutionResult>(null!);
        }

        private sealed class ThrowingExecutor : IWorkItemExecutor
        {
            public Task<WorkItemExecutionResult> ExecuteAsync(WorkItem task, CancellationToken cancellationToken)
                => throw new InvalidOperationException("test failure");
        }

        private sealed class FakeClock : IClock
        {
            public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        }
    }
}
