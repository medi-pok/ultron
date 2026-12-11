# Local Inference Setup

ULTRON can send Researcher prompts to a local llama.cpp server using the OpenAI-compatible chat-completions API. The adapter is deliberately restricted to loopback HTTP addresses; it rejects remote hosts, HTTPS endpoints, URL credentials and query strings.

## What is implemented

- A .NET adapter implementing Core's IInferenceProvider.
- POST requests to /v1/chat/completions with system/user messages and a bounded output-token setting.
- Response parsing for generated text, model ID and token usage.
- Request cancellation and a five-minute default client timeout.
- No process launching, model downloading, external network calls or API keys.
- Desktop configuration through environment variables.

The adapter does not install or start llama.cpp. The operator supplies a trusted local llama.cpp build and a GGUF model.

## Start the local server

In a PowerShell window, start llama.cpp with a model you already have:

    .\llama-server.exe -m "D:\Models\your-model.gguf" --host 127.0.0.1 --port 8080 --alias local-model -c 4096

Keep the server bound to 127.0.0.1. Do not expose it on 0.0.0.0 or a public network interface.

In the same PowerShell window, configure ULTRON and launch the Godot .NET desktop project:

    $env:ULTRON_LLAMACPP_URL = "http://127.0.0.1:8080"
    $env:ULTRON_LLAMACPP_MODEL = "local-model"
    godot --path "src/Ultron.Desktop" --editor

Open and run the main project from the Godot .NET editor if you prefer the GUI. The environment variables must be inherited by the ULTRON process.

If the variables are absent, the Researcher honestly remains Waiting with a configuration explanation. If the server is configured but unavailable, the task records a failure from the provider request; ULTRON does not claim inference succeeded.

## Limits

- This first adapter supports one local llama.cpp server endpoint and non-streaming chat completions.
- It does not manage model downloads, model loading/unloading, context sizing, GPU offload or server process lifetime.
- The model ID should match the server alias if the server is configured with one.
- A successful model response is not proof that a research task's claims are correct. Verification and local document tools are separate milestones.
- Do not add GGUF weights, private documents or credentials to Git.
