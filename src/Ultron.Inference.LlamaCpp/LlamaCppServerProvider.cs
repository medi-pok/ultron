using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Ultron.Core.AI;

[assembly: InternalsVisibleTo("Ultron.Core.Tests")]

namespace Ultron.Inference.LlamaCpp;

/// <summary>
/// OpenAI-compatible llama.cpp server adapter restricted to loopback HTTP.
/// It never starts a process, downloads a model, or contacts a remote host.
/// </summary>
public sealed class LlamaCppServerProvider : IInferenceProvider, IDisposable
{
    private readonly Uri _completionUri;
    private readonly string _modelId;
    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;
    private bool _disposed;

    public LlamaCppServerProvider(
        Uri serverBaseUri,
        string modelId = "local-model")
        : this(serverBaseUri, modelId, CreateSafeHttpClient(), ownsHttpClient: true)
    {
    }

    // Test-only injection. Production callers cannot supply a handler/client that
    // changes redirect, proxy, cookie, or endpoint-boundary behavior.
    internal LlamaCppServerProvider(
        Uri serverBaseUri,
        string modelId,
        HttpClient httpClient)
        : this(serverBaseUri, modelId, httpClient, ownsHttpClient: false)
    {
    }

    internal LlamaCppServerProvider(
        Uri serverBaseUri,
        HttpClient httpClient)
        : this(serverBaseUri, "local-model", httpClient, ownsHttpClient: false)
    {
    }

    private LlamaCppServerProvider(
        Uri serverBaseUri,
        string modelId,
        HttpClient httpClient,
        bool ownsHttpClient)
    {
        ArgumentNullException.ThrowIfNull(serverBaseUri);
        if (!serverBaseUri.IsAbsoluteUri
            || !string.Equals(serverBaseUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || !serverBaseUri.IsLoopback
            || !string.IsNullOrEmpty(serverBaseUri.UserInfo)
            || !string.IsNullOrEmpty(serverBaseUri.Query)
            || !string.IsNullOrEmpty(serverBaseUri.Fragment))
        {
            throw new ArgumentException(
                "The llama.cpp server must be an absolute loopback HTTP URL, such as http://127.0.0.1:8080.",
                nameof(serverBaseUri));
        }

        if (string.IsNullOrWhiteSpace(modelId))
            throw new ArgumentException("A model identifier is required.", nameof(modelId));

        _completionUri = new Uri(serverBaseUri, "/v1/chat/completions");
        _modelId = modelId.Trim();
        _ownsHttpClient = ownsHttpClient;
        _httpClient = httpClient;
    }

    internal static SocketsHttpHandler CreateSafeHandler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false
    };

    private static HttpClient CreateSafeHttpClient() =>
        new(CreateSafeHandler())
        {
            Timeout = TimeSpan.FromMinutes(5)
        };

    public string ProviderId => "llama.cpp-server";

    public async Task<InferenceResponse> GenerateAsync(
        InferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.AgentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SystemPrompt);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.UserPrompt);

        if (request.MaxOutputTokens is < 1 or > 8192)
            throw new ArgumentOutOfRangeException(
                nameof(request), "MaxOutputTokens must be between 1 and 8192.");

        var startedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        using var response = await _httpClient.PostAsJsonAsync(
            _completionUri,
            new
            {
                model = _modelId,
                messages = new[]
                {
                    new { role = "system", content = request.SystemPrompt },
                    new { role = "user", content = request.UserPrompt }
                },
                max_tokens = request.MaxOutputTokens,
                stream = false
            },
            cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);
            if (errorBody.Length > 512)
                errorBody = errorBody[..512];

            throw new HttpRequestException(
                $"Local llama.cpp server returned HTTP {(int)response.StatusCode}. See restricted diagnostic logs.",
                null,
                response.StatusCode);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(
            stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        var root = document.RootElement;
        if (!root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0
            || !choices[0].TryGetProperty("message", out var message)
            || !message.TryGetProperty("content", out var content)
            || content.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException(
                "The local inference server returned an unexpected chat-completion response.");
        }

        var text = content.GetString() ?? string.Empty;
        var returnedModel = root.TryGetProperty("model", out var modelElement)
            && modelElement.ValueKind == JsonValueKind.String
                ? modelElement.GetString()
                : null;

        int? promptTokens = null;
        int? completionTokens = null;
        if (root.TryGetProperty("usage", out var usage)
            && usage.ValueKind == JsonValueKind.Object)
        {
            if (usage.TryGetProperty("prompt_tokens", out var promptElement)
                && promptElement.TryGetInt32(out var promptValue))
                promptTokens = promptValue;
            if (usage.TryGetProperty("completion_tokens", out var completionElement)
                && completionElement.TryGetInt32(out var completionValue))
                completionTokens = completionValue;
        }

        return new InferenceResponse(
            text,
            string.IsNullOrWhiteSpace(returnedModel) ? _modelId : returnedModel,
            System.Diagnostics.Stopwatch.GetElapsedTime(startedAt),
            promptTokens,
            completionTokens);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        if (_ownsHttpClient)
            _httpClient.Dispose();

        _disposed = true;
    }
}
