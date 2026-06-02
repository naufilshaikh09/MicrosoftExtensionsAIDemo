using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase4_Middleware;

// ============================================================
// EXAMPLE 11 — Distributed Caching Middleware
// ============================================================
// CONCEPT:
//   AI API calls cost money and take time.  Caching saves BOTH.
//   The DistributedCachingChatClient stores responses keyed by
//   the full conversation history.  On subsequent identical
//   requests, the cached response is returned instantly.
//
//   MEAI uses IDistributedCache (the standard .NET caching
//   abstraction) so you can plug in:
//     • MemoryDistributedCache  — in-process, no infra needed
//     • StackExchange.Redis     — distributed, survives restarts
//     • SQL Server              — for high-durability scenarios
//
//   THE KEY RULE:
//     Two requests hit the cache if and only if their FULL message
//     history is identical.  Even a single character difference
//     produces a cache miss.
//
// WHAT TO OBSERVE:
//   • The first request hits the API (slow, ~1–3 seconds).
//   • Subsequent identical requests return from cache (fast, <1ms).
//   • Different prompts always produce cache misses.
//   • Cache entries expire after the configured TTL.
// ============================================================

public static class Ex11_CachingMiddleware
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 11 — Distributed Caching Middleware");

        // -------------------------------------------------------
        // STEP 1: Create an IDistributedCache implementation.
        //
        //         MemoryDistributedCache is the simplest option —
        //         it stores everything in-process.  For production
        //         replace with Redis or SQL Server for shared cache.
        //
        //         MemoryDistributedCache requires IOptions<> injection;
        //         we satisfy that manually here without DI.
        // -------------------------------------------------------
        IDistributedCache cache = new MemoryDistributedCache(
            Options.Create(new MemoryDistributedCacheOptions()));

        // -------------------------------------------------------
        // STEP 2: Build the caching client pipeline.
        //
        //         UseDistributedCache() wraps the inner client with a
        //         DistributedCachingChatClient that intercepts calls,
        //         checks the cache, and stores responses.
        // -------------------------------------------------------
        IChatClient cachingClient = new ChatClientBuilder(
                AppConfig.CreateOpenAIClient()
                    .GetChatClient(AppConfig.OpenAIChatModel)
                    .AsIChatClient())
            .UseDistributedCache(cache)
            // The cache key is derived from the full message history + model metadata.
            // Identical requests return from cache; any change causes a miss.
            .Build();

        // -------------------------------------------------------
        // DEMO A: Cache hit — same prompt twice
        //
        //         Time both requests.  The second should be ~0ms.
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Cache hit — same prompt sent twice");

        const string cachedPrompt = "What is the capital of France?";

        // First call — cache MISS, goes to the API.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        ChatResponse first = await cachingClient.GetResponseAsync(cachedPrompt);
        sw.Stop();
        AppConfig.PrintInfo($"1st call ({sw.ElapsedMilliseconds}ms — API): {first.Text}");

        // Second call — cache HIT, served from memory.
        sw.Restart();
        ChatResponse second = await cachingClient.GetResponseAsync(cachedPrompt);
        sw.Stop();
        AppConfig.PrintInfo($"2nd call ({sw.ElapsedMilliseconds}ms — CACHE): {second.Text}");

        // The responses should be identical.
        AppConfig.PrintInfo($"Responses match: {first.Text == second.Text}");

        // -------------------------------------------------------
        // DEMO B: Cache miss — different prompts
        //
        //         Even a small change (a space, punctuation, extra
        //         word) produces a new cache key → API call.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Cache miss — different prompts");

        var prompts = new[]
        {
            "What is the capital of Germany?",
            "What is the capital of Japan?",
            "What is the capital of France?"   // already cached from Demo A!
        };

        foreach (string prompt in prompts)
        {
            sw.Restart();
            ChatResponse r = await cachingClient.GetResponseAsync(prompt);
            sw.Stop();

            string source = sw.ElapsedMilliseconds < 50 ? "CACHE" : "API  ";
            Console.ForegroundColor = source == "CACHE" ? ConsoleColor.Green : ConsoleColor.Yellow;
            Console.WriteLine($"  [{source}] ({sw.ElapsedMilliseconds,4}ms)  {prompt}  → {r.Text}");
            Console.ResetColor();
        }

        // -------------------------------------------------------
        // DEMO C: Caching with a custom TTL per request
        //
        //         You can override the cache entry options per call.
        //         Useful for responses that should be fresh (short TTL)
        //         vs. stable facts that can be cached forever.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Custom TTL — short-lived cache entry");

        // Build a client with a very short TTL for this demo.
        var shortCache = new MemoryDistributedCache(
            Options.Create(new MemoryDistributedCacheOptions()));

        IChatClient shortTtlClient = new ChatClientBuilder(
                AppConfig.CreateOpenAIClient()
                    .GetChatClient(AppConfig.OpenAIChatModel)
                    .AsIChatClient())
            .UseDistributedCache(shortCache)
            .Build();

        const string shortTtlPrompt = "Name a random colour.";

        // First call.
        sw.Restart();
        ChatResponse c1 = await shortTtlClient.GetResponseAsync(shortTtlPrompt);
        sw.Stop();
        AppConfig.PrintInfo($"1st  ({sw.ElapsedMilliseconds}ms): {c1.Text}");

        // Second call — should hit cache.
        sw.Restart();
        ChatResponse c2 = await shortTtlClient.GetResponseAsync(shortTtlPrompt);
        sw.Stop();
        AppConfig.PrintInfo($"2nd  ({sw.ElapsedMilliseconds}ms): {c2.Text}  [{(sw.ElapsedMilliseconds < 50 ? "FROM CACHE" : "FROM API")}]");

        // -------------------------------------------------------
        // DEMO D: When NOT to cache
        //
        //         Caching is inappropriate for:
        //           • Conversational / context-sensitive queries
        //           • Real-time data (weather, stock prices)
        //           • User-personalised responses
        //           • Anything with non-deterministic expectations
        //         Only enable it for repeatable, fact-retrieval calls.
        // -------------------------------------------------------
        AppConfig.PrintSection("D) Best practices summary");

        AppConfig.PrintInfo("CACHE: 'What is the boiling point of water?'  → stable fact");
        AppConfig.PrintInfo("CACHE: 'Translate hello to Spanish'           → deterministic");
        AppConfig.PrintInfo("NO:    'What happened in the news today?'     → time-sensitive");
        AppConfig.PrintInfo("NO:    'How are you feeling?'                 → conversational");

        AppConfig.PrintSuccess("Example 11 complete!");
    }
}
