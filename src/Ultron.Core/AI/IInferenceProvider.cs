namespace Ultron.Core.AI;

public sealed record InferenceRequest(
    string AgentId,
    string SystemPrompt,
    string UserPrompt,
    int MaxOutputTokens = 1024);

public sealed record InferenceResponse(
    string Text,
    string ModelId,
    TimeSpan Elapsed,
    int? PromptTokens = null,
    int? CompletionTokens = null);

public interface IInferenceProvider
{
    string ProviderId { get; }
    Task<InferenceResponse> GenerateAsync(
        InferenceRequest request,
        CancellationToken cancellationToken = default);
}
