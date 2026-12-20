using System.Net;
using System.Text;
using System.Text.Json;
using Ultron.Core.AI;
using Ultron.Inference.LlamaCpp;
using Xunit;

namespace Ultron.Core.Tests;

public sealed class LlamaCppServerProviderTests
{
    [Fact]
    public void ProductionHandlerDisablesRedirectsCookiesAndProxy()
    {
        using var handler = LlamaCppServerProvider.CreateSafeHandler();

        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseCookies);
        Assert.False(handler.UseProxy);
    }

    [Fact]
    public async Task GenerateAsyncPostsChatRequestAndParsesResponse()
    {
        HttpRequestMessage? capturedRequest = null;
        string? capturedBody = null;
        using var client = new HttpClient(new StubHandler(async request =>
        {
            capturedRequest = request;
            capturedBody = await request.Content!.ReadAsStringAsync();
            return JsonResponse("""
                {
                  "model": "qwen-local",
                  "choices": [{ "message": { "role": "assistant", "content": "Local response." } }],
                  "usage": { "prompt_tokens": 24, "completion_tokens": 7 }
                }
                """);
        }));
        using var provider = new LlamaCppServerProvider(
            new Uri("http://127.0.0.1:8080/"),
            "qwen-local",
            client);

        var result = await provider.GenerateAsync(
            new InferenceRequest("researcher", "You are a researcher.", "Summarize this." ));

        Assert.Equal("Local response.", result.Text);
        Assert.Equal("qwen-local", result.ModelId);
        Assert.Equal(24, result.PromptTokens);
        Assert.Equal(7, result.CompletionTokens);
        var sentRequest = capturedRequest
            ?? throw new InvalidOperationException("The HTTP request was not captured.");
        Assert.Equal(HttpMethod.Post, sentRequest.Method);
        Assert.Equal("http://127.0.0.1:8080/v1/chat/completions", sentRequest.RequestUri!.ToString());

        using var body = JsonDocument.Parse(capturedBody!);
        Assert.Equal("qwen-local", body.RootElement.GetProperty("model").GetString());
        Assert.False(body.RootElement.GetProperty("stream").GetBoolean());
        Assert.Equal(2, body.RootElement.GetProperty("messages").GetArrayLength());
    }

    [Theory]
    [InlineData("https://127.0.0.1:8080")]
    [InlineData("http://example.com:8080")]
    [InlineData("http://127.0.0.1:8080/?token=secret")]
    [InlineData("http://user:pass@127.0.0.1:8080")]
    public void ConstructorRejectsNonLocalOrUnsafeEndpoints(string endpoint)
    {
        Assert.Throws<ArgumentException>(() =>
            new LlamaCppServerProvider(new Uri(endpoint)));
    }

    [Fact]
    public async Task GenerateAsyncReportsLocalServerErrors()
    {
        using var client = new HttpClient(new StubHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("model is not loaded")
            })));
        using var provider = new LlamaCppServerProvider(
            new Uri("http://localhost:8080"),
            httpClient: client);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            provider.GenerateAsync(new InferenceRequest(
                "researcher", "System", "User")));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        Assert.DoesNotContain("model is not loaded", exception.Message);
        Assert.Contains("503", exception.Message);
    }

    [Fact]
    public async Task GenerateAsyncRejectsUnexpectedResponseShape()
    {
        using var client = new HttpClient(new StubHandler(_ =>
            Task.FromResult(JsonResponse("""{ "choices": [] }"""))));
        using var provider = new LlamaCppServerProvider(
            new Uri("http://127.0.0.1:8080"),
            httpClient: client);

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            provider.GenerateAsync(new InferenceRequest(
                "researcher", "System", "User")));
    }

    [Fact]
    public async Task GenerateAsyncAcceptsNullUsageMetadata()
    {
        using var client = new HttpClient(new StubHandler(_ =>
            Task.FromResult(JsonResponse("""
                {
                  "model": "qwen-local",
                  "choices": [{ "message": { "role": "assistant", "content": "Still valid." } }],
                  "usage": null
                }
                """))));
        using var provider = new LlamaCppServerProvider(
            new Uri("http://127.0.0.1:8080"), httpClient: client);

        var result = await provider.GenerateAsync(
            new InferenceRequest("researcher", "System", "User"));

        Assert.Equal("Still valid.", result.Text);
        Assert.Null(result.PromptTokens);
        Assert.Null(result.CompletionTokens);
    }


    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHandler(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => send(request);
    }
}
