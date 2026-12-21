using System.Collections.Generic;
using Ultron.Core.Events;
using Ultron.Core.Tasks;

namespace Ultron.Core.Persistence;

/// <summary>Durable transaction boundary for the desktop's authoritative task state.</summary>
public interface ITaskMutationPersistence
{
    IReadOnlyList<WorkItem> LoadAll();
    /// <summary>Atomically commits every snapshot and event, or commits none.</summary>
    void Commit(IReadOnlyList<WorkItem> tasks, IReadOnlyList<UltronEvent> events);
}
