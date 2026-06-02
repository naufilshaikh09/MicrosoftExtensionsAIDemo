# Microsoft.Extensions.AI — Comprehensive Learning Project

A self-paced, richly-commented .NET 10 console project that teaches every major topic in `Microsoft.Extensions.AI` through 16 runnable examples, organized in progressive phases from zero to a full production-patterned chatbot.

---

## Prerequisites

| Requirement | Details |
|-------------|---------|
| .NET SDK | 10.0 or later (`dotnet --version`) |
| OpenAI API key | [platform.openai.com](https://platform.openai.com) — free tier works for all examples |
| Optional: Ollama | For local/offline model support — [ollama.com](https://ollama.com) |

---

## Setup

### 1. Configure your API key

**Option A — Environment variable (recommended)**
```bash
export OPENAI_API_KEY=sk-...          # macOS / Linux
$env:OPENAI_API_KEY = "sk-..."        # Windows PowerShell
```

**Option B — appsettings.json**

Edit `appsettings.json` in the project root:
```json
{
  "AI": {
    "OpenAI": {
      "ApiKey": "sk-YOUR_KEY_HERE",
      "ChatModel": "gpt-4o-mini",
      "EmbeddingModel": "text-embedding-3-small"
    }
  }
}
```

> The environment variable always takes priority over `appsettings.json`.

### 2. Run the project

```bash
dotnet run
```

You will see an interactive numbered menu. Enter any number to run that example.

---

## Project Structure

```
MicrosoftExtensionsAIDemo/
├── Program.cs                        # Interactive numbered menu
├── appsettings.json                  # API keys / endpoints (do not commit)
├── Config/
│   └── AppConfig.cs                  # Reads config from env + appsettings.json
└── Examples/
    ├── Phase1_Foundation/
    │   ├── Ex01_BasicChat.cs
    │   ├── Ex02_Streaming.cs
    │   ├── Ex03_MultiTurnChat.cs
    │   └── Ex04_ChatOptions.cs
    ├── Phase2_AdvancedChat/
    │   ├── Ex05_StructuredOutput.cs
    │   ├── Ex06_MultiModal.cs
    │   └── Ex07_FunctionCalling.cs
    ├── Phase3_Embeddings/
    │   ├── Ex08_BasicEmbeddings.cs
    │   └── Ex09_SemanticSearch.cs
    ├── Phase4_Middleware/
    │   ├── Ex10_LoggingMiddleware.cs
    │   ├── Ex11_CachingMiddleware.cs
    │   ├── Ex12_OpenTelemetry.cs
    │   └── Ex13_CustomMiddleware.cs
    ├── Phase5_DI_Testing/
    │   ├── Ex14_DependencyInjection.cs
    │   └── Ex15_MockTesting.cs
    └── Phase6_Capstone/
        └── Ex16_MiniChatbot.cs
```

---

## NuGet Packages

| Package | Purpose |
|---------|---------|
| `Microsoft.Extensions.AI` | Core abstractions + middleware pipeline |
| `Microsoft.Extensions.AI.OpenAI` | OpenAI / Azure OpenAI provider adapter |
| `OllamaSharp` | Local Ollama models (offline alternative) |
| `Microsoft.Extensions.Hosting` | Generic Host for DI examples |
| `Microsoft.Extensions.Caching.Memory` | In-memory `IDistributedCache` for caching examples |
| `OpenTelemetry.Exporter.Console` | Prints OTEL traces to console |
| `Microsoft.Extensions.Configuration.Json` | Reads `appsettings.json` |

---

## Examples Reference

### Phase 1 — Foundation

| # | File | Key Concepts |
|---|------|-------------|
| 01 | `Ex01_BasicChat.cs` | `IChatClient`, `ChatMessage`, `ChatRole`, `ChatResponse.Text`, `UsageDetails` |
| 02 | `Ex02_Streaming.cs` | `GetStreamingResponseAsync`, `IAsyncEnumerable<ChatResponseUpdate>`, `CancellationToken` |
| 03 | `Ex03_MultiTurnChat.cs` | Conversation history (`List<ChatMessage>`), stateless model pattern, interactive REPL |
| 04 | `Ex04_ChatOptions.cs` | `Temperature`, `MaxOutputTokens`, `TopP`, `StopSequences`, `FrequencyPenalty`, `Seed` |

### Phase 2 — Advanced Chat

| # | File | Key Concepts |
|---|------|-------------|
| 05 | `Ex05_StructuredOutput.cs` | `GetResponseAsync<T>()`, `ChatResponse<T>.Result`, automatic JSON schema + deserialisation |
| 06 | `Ex06_MultiModal.cs` | `DataContent` (bytes), `UriContent` (URL), `TextContent`, vision models (gpt-4o) |
| 07 | `Ex07_FunctionCalling.cs` | `AIFunctionFactory.Create()`, `FunctionCallContent`, `FunctionResultContent`, manual tool loop |

### Phase 3 — Embeddings

| # | File | Key Concepts |
|---|------|-------------|
| 08 | `Ex08_BasicEmbeddings.cs` | `IEmbeddingGenerator<string, Embedding<float>>`, `GenerateAsync()`, cosine similarity |
| 09 | `Ex09_SemanticSearch.cs` | In-memory vector store, semantic search, RAG (Retrieval-Augmented Generation) |

### Phase 4 — Middleware Pipeline

| # | File | Key Concepts |
|---|------|-------------|
| 10 | `Ex10_LoggingMiddleware.cs` | `ChatClientBuilder`, `UseLogging()`, `UseFunctionInvocation()` (automatic tool dispatch) |
| 11 | `Ex11_CachingMiddleware.cs` | `UseDistributedCache()`, `IDistributedCache`, cache hit/miss timing |
| 12 | `Ex12_OpenTelemetry.cs` | `UseOpenTelemetry()`, traces, metrics, `EnableSensitiveData` |
| 13 | `Ex13_CustomMiddleware.cs` | `DelegatingChatClient`, token budget, PII redaction, timing, stacked pipeline |

### Phase 5 — DI & Testing

| # | File | Key Concepts |
|---|------|-------------|
| 14 | `Ex14_DependencyInjection.cs` | `AddChatClient()`, `AddEmbeddingGenerator()`, `AddKeyedSingleton`, constructor injection |
| 15 | `Ex15_MockTesting.cs` | `FakeChatClient` (manual mock), recorded calls, error simulation, DI test override |

### Phase 6 — Capstone

| # | File | Key Concepts |
|---|------|-------------|
| 16 | `Ex16_MiniChatbot.cs` | Full production pattern: DI + multi-turn + 3 tools + caching + OTEL + custom middleware |

---

## Key Concepts at a Glance

### The provider abstraction
```csharp
// Wrap any provider in IChatClient — same API regardless of backend
IChatClient client = new OpenAIClient(key)
    .GetChatClient("gpt-4o-mini")
    .AsIChatClient();

// OR local Ollama — exact same code below this line
// IChatClient client = new OllamaApiClient(uri, "llama3.2");
```

### The middleware pipeline
```csharp
// Production-ready pipeline assembled once at startup
IChatClient client = new ChatClientBuilder(innerClient)
    .UseDistributedCache(cache)   // cache identical requests
    .UseFunctionInvocation()       // auto-execute tool calls
    .UseLogging(loggerFactory)     // log every call
    .UseOpenTelemetry(loggerFactory) // emit traces + metrics
    .Build();
```

### Structured output
```csharp
record Person(string Name, int Age);

Person? person = (await client.GetResponseAsync<Person>(
    "Create a person named Alice aged 30")).Result;
```

### Dependency Injection
```csharp
// ASP.NET Core / Generic Host setup
services.AddChatClient(inner)
    .UseLogging()           // ILoggerFactory resolved from DI
    .UseDistributedCache(); // IDistributedCache resolved from DI

// Your service — no mention of OpenAI
public class MyService(IChatClient chat) { ... }
```

---

## Using Ollama (Local / Offline)

Every example has a commented-out Ollama alternative:

1. Install Ollama: `brew install ollama` (macOS)
2. Pull a model: `ollama pull llama3.2`
3. In each example, uncomment:
```csharp
// IChatClient chatClient = new OllamaApiClient(
//     new Uri(AppConfig.OllamaBaseUrl), AppConfig.OllamaChatModel);
```

No API key needed. Works completely offline.

---

## Recommended Learning Order

1. **Ex01** — understand the abstraction
2. **Ex02** — add streaming
3. **Ex03** — build a real conversation
4. **Ex04** — tune the model
5. **Ex05** — get typed results
6. **Ex07** — teach the model to call code
7. **Ex08–09** — understand embeddings and semantic search
8. **Ex10–13** — master the middleware pipeline
9. **Ex14–15** — integrate with DI and test properly
10. **Ex16** — put it all together

---

## Resources

- [Microsoft.Extensions.AI Documentation](https://learn.microsoft.com/dotnet/ai/microsoft-extensions-ai)
- [MEAI GitHub Repository](https://github.com/dotnet/extensions/tree/main/src/Libraries/Microsoft.Extensions.AI)
- [.NET AI Building Blocks Blog Post](https://devblogs.microsoft.com/dotnet/dotnet-ai-essentials-the-core-building-blocks-explained/)
- [OpenAI API Reference](https://platform.openai.com/docs/api-reference)
- [OllamaSharp GitHub](https://github.com/awaescher/OllamaSharp)
