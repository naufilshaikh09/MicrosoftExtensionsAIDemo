using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MicrosoftExtensionsAIDemo.Config;
using Microsoft.Extensions.Caching.Distributed;

namespace MicrosoftExtensionsAIDemo.Examples.Phase5_DI_Testing;

// ============================================================
// EXAMPLE 14 — Dependency Injection Integration
// ============================================================
// CONCEPT:
//   Microsoft.Extensions.AI is designed to work seamlessly with
//   the .NET Dependency Injection (DI) container.  You register
//   IChatClient and IEmbeddingGenerator just like any other
//   service, and the rest of the app receives them through
//   constructor injection — the standard .NET pattern.
//
//   This is critical because it:
//     1. Decouples your code from the specific AI provider.
//     2. Makes your services easily testable (see Ex15).
//     3. Allows the middleware pipeline to be configured once
//        at startup and shared across the whole app.
//     4. Works identically in ASP.NET Core, Worker Services,
//        console apps, and Azure Functions.
//
// KEY METHODS:
//   services.AddChatClient(...)           — register IChatClient
//   services.AddEmbeddingGenerator(...)   — register IEmbeddingGenerator
//   services.AddKeyedChatClient(...)      — register with a key (multiple clients)
//
// WHAT TO OBSERVE:
//   • Services receive IChatClient without knowing which provider.
//   • The full middleware pipeline is assembled once at registration.
//   • Keyed services let you inject different clients per use case.
// ============================================================

// -------------------------------------------------------
// Application services — these are what you'd write in a
// real app.  They declare IChatClient / IEmbeddingGenerator
// as constructor parameters and DON'T know about the provider.
// -------------------------------------------------------

public class ContentSummariser
{
    private readonly IChatClient _chat;
    private readonly ILogger<ContentSummariser> _logger;

    // Constructor injection — the DI container provides IChatClient.
    // No mention of OpenAI, Ollama, or any specific provider here.
    public ContentSummariser(IChatClient chat, ILogger<ContentSummariser> logger)
    {
        _chat = chat;
        _logger = logger;
    }

    public async Task<string> SummariseAsync(string text, CancellationToken ct = default)
    {
        _logger.LogInformation("Summarising {Length}-char document.", text.Length);

        ChatResponse response = await _chat.GetResponseAsync(
        [
            new ChatMessage(ChatRole.System, "Summarise the following text in one sentence."),
            new ChatMessage(ChatRole.User, text)
        ], cancellationToken: ct);

        return response.Text ?? string.Empty;
    }
}

public class DocumentSearchService
{
    private readonly IEmbeddingGenerator<string, Embedding<float>> _embedder;
    private readonly IChatClient _chat;
    private readonly ILogger<DocumentSearchService> _logger;

    public DocumentSearchService(
        IEmbeddingGenerator<string, Embedding<float>> embedder,
        IChatClient chat,
        ILogger<DocumentSearchService> logger)
    {
        _embedder = embedder;
        _chat = chat;
        _logger = logger;
    }

    public async Task<string> AnswerFromDocsAsync(string query, string[] docs)
    {
        _logger.LogInformation("Searching {Count} documents for: {Query}", docs.Length, query);

        // Embed query and docs, find best match.
        Embedding<float> queryEmb = await _embedder.GenerateAsync(query);
        GeneratedEmbeddings<Embedding<float>> docEmbs = await _embedder.GenerateAsync(docs);

        int bestIdx = 0;
        float bestScore = float.MinValue;
        for (int i = 0; i < docs.Length; i++)
        {
            float score = CosineSimilarity(queryEmb.Vector.Span, docEmbs[i].Vector.Span);
            if (score > bestScore) { bestScore = score; bestIdx = i; }
        }

        string context = docs[bestIdx];
        ChatResponse answer = await _chat.GetResponseAsync(
        [
            new ChatMessage(ChatRole.System,
                "Answer the question based only on the provided context."),
            new ChatMessage(ChatRole.User,
                $"Context: {context}\n\nQuestion: {query}")
        ]);

        return answer.Text ?? string.Empty;
    }

    private static float CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        float dot = 0f, mA = 0f, mB = 0f;
        for (int i = 0; i < a.Length; i++) { dot += a[i]*b[i]; mA += a[i]*a[i]; mB += b[i]*b[i]; }
        return dot / (MathF.Sqrt(mA) * MathF.Sqrt(mB));
    }
}

public static class Ex14_DependencyInjection
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 14 — Dependency Injection Integration");

        // -------------------------------------------------------
        // STEP 1: Build the Generic Host with DI.
        //
        //         In a real app this is Program.cs:
        //           var builder = WebApplication.CreateBuilder(args);
        //         or:
        //           Host.CreateApplicationBuilder(args)
        //
        //         Here we create it manually for the demo.
        // -------------------------------------------------------
        using IHost host = Host.CreateDefaultBuilder()
            .ConfigureServices((_, services) =>
            {
                // ── Cache (needed by caching middleware) ──
                services.AddSingleton<IDistributedCache>(_ =>
                    new MemoryDistributedCache(
                        Options.Create(new MemoryDistributedCacheOptions())));

                // ── IChatClient registration ──
                //
                // AddChatClient takes the inner IChatClient and returns a
                // ChatClientBuilder.  Chain .UseXxx() to add middleware.
                // Middleware that needs DI services (ILoggerFactory, IDistributedCache)
                // resolves them automatically from the container at Build() time.
                services.AddChatClient(
                        AppConfig.CreateOpenAIClient()
                            .GetChatClient(AppConfig.OpenAIChatModel)
                            .AsIChatClient())
                    .UseLogging()           // resolves ILoggerFactory from DI
                    .UseDistributedCache(); // resolves IDistributedCache from DI

                // ── IEmbeddingGenerator registration ──
                services.AddEmbeddingGenerator(
                    AppConfig.CreateOpenAIClient()
                        .GetEmbeddingClient(AppConfig.OpenAIEmbeddingModel)
                        .AsIEmbeddingGenerator());

                // ── Application services ──
                // These inject IChatClient / IEmbeddingGenerator automatically.
                services.AddTransient<ContentSummariser>();
                services.AddTransient<DocumentSearchService>();
            })
            .Build();

        // -------------------------------------------------------
        // DEMO A: Resolve and use ContentSummariser via DI
        //
        //         The host resolves ContentSummariser, which
        //         internally receives IChatClient via constructor injection.
        // -------------------------------------------------------
        AppConfig.PrintSection("A) ContentSummariser — injected IChatClient");

        var summariser = host.Services.GetRequiredService<ContentSummariser>();

        string longText = """
            Microsoft .NET is a free, open-source, cross-platform framework for building 
            modern applications. Originally launched as .NET Framework in 2002, it has 
            evolved into a unified platform that supports web, mobile, desktop, cloud, 
            IoT, and AI workloads. With C# as the primary language, .NET provides a rich 
            standard library, high performance, and excellent tooling through Visual Studio 
            and VS Code.
            """;

        string summary = await summariser.SummariseAsync(longText);
        AppConfig.PrintInfo($"Summary: {summary}");

        // -------------------------------------------------------
        // DEMO B: Resolve and use DocumentSearchService via DI
        //
        //         This service uses BOTH IChatClient and
        //         IEmbeddingGenerator — both injected automatically.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) DocumentSearchService — both IChatClient + IEmbeddingGenerator");

        var search = host.Services.GetRequiredService<DocumentSearchService>();

        string[] docs =
        [
            ".NET GC automatically manages memory using generational collection.",
            "LINQ allows querying collections with lambda expressions.",
            "async/await prevents blocking threads during I/O operations.",
            "Records are immutable reference types with value equality."
        ];

        string answer = await search.AnswerFromDocsAsync(
            "How does .NET avoid manual memory management?", docs);

        AppConfig.PrintInfo($"Answer: {answer}");

        // -------------------------------------------------------
        // DEMO C: Keyed services — multiple IChatClient instances
        //
        //         Register two different clients under different keys.
        //         Use [FromKeyedServices("key")] in constructors or
        //         GetKeyedService<T>("key") from the container.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Keyed services — multiple IChatClient registrations");

        // We build a mini host specifically for this demo.
        using IHost keyedHost = Host.CreateDefaultBuilder()
            .ConfigureServices((_, s) =>
            {
                // "fast" client — cheaper model, no caching
                s.AddKeyedSingleton<IChatClient>("fast",
                    (_, _) => AppConfig.CreateOpenAIClient()
                        .GetChatClient("gpt-4o-mini")
                        .AsIChatClient());

                // "smart" client — better model, with caching
                s.AddKeyedSingleton<IChatClient>("smart",
                    (_, _) => AppConfig.CreateOpenAIClient()
                        .GetChatClient("gpt-4o")
                        .AsIChatClient());
            })
            .Build();

        // Resolve by key.
        IChatClient fastClient  = keyedHost.Services.GetRequiredKeyedService<IChatClient>("fast");
        IChatClient smartClient = keyedHost.Services.GetRequiredKeyedService<IChatClient>("smart");

        AppConfig.PrintInfo("Both clients resolved successfully from keyed DI.");
        AppConfig.PrintInfo($"Fast  client: {fastClient.GetType().Name}");
        AppConfig.PrintInfo($"Smart client: {smartClient.GetType().Name}");

        // -------------------------------------------------------
        // DEMO D: Service lifetime summary
        // -------------------------------------------------------
        AppConfig.PrintSection("D) Lifetime recommendations");

        Console.WriteLine("""
              IChatClient             → Singleton (thread-safe, share HTTP connections)
              IEmbeddingGenerator     → Singleton (same reason)
              Application services    → Transient or Scoped (depends on your app)
              
              In ASP.NET Core:
                builder.Services.AddChatClient(...) → registered as Singleton by default
                Use AddScopedChatClient for per-request IChatClient if needed
          """);

        AppConfig.PrintSuccess("Example 14 complete!");
    }
}
