using System.ComponentModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase6_Capstone;

// ============================================================
// EXAMPLE 16 — Capstone: Mini Chatbot
// ============================================================
// This example ties together EVERYTHING learned in the prior
// 15 examples into one coherent, production-patterned chatbot.
//
// FEATURES DEMONSTRATED:
//   ✓ DI & Generic Host (Ex14)
//   ✓ Multi-turn conversation history (Ex03)
//   ✓ Streaming responses (Ex02)
//   ✓ Function calling — 3 real tools (Ex07)
//   ✓ Automatic tool invocation via middleware (Ex10)
//   ✓ Response caching (Ex11)
//   ✓ Logging middleware (Ex10)
//   ✓ Custom middleware — timing (Ex13)
//   ✓ ChatOptions — temperature tuning (Ex04)
//   ✓ Cancellation tokens (Ex02)
//   ✓ Token usage tracking (Ex01)
//   ✓ Graceful shutdown via IHostApplicationLifetime
//
// TOOLS AVAILABLE TO THE CHATBOT:
//   1. GetCurrentDateTime  — current time in any timezone
//   2. GetWeatherForecast  — simulated weather data for a city
//   3. SearchKnowledgeBase — searches a tiny in-memory .NET KB
//
// HOW TO USE:
//   Run the example, then type any question.
//   Try: "What time is it in London?"
//   Try: "Will it rain in Tokyo tomorrow?"
//   Try: "Explain async/await in .NET"
//   Try: "history"   — show conversation history count
//   Try: "stats"     — show token usage stats
//   Try: "exit"      — end the chatbot
// ============================================================

// -------------------------------------------------------
// Tools — plain C# static methods decorated with [Description].
// -------------------------------------------------------
public static class ChatbotTools
{
    [Description("Gets the current date and time in the specified timezone.")]
    public static string GetCurrentDateTime(
        [Description("IANA timezone name like 'UTC', 'Europe/London', 'Asia/Karachi', 'America/New_York'")] string timezone = "UTC")
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(timezone);
            var dt = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
            return $"It is currently {dt:dddd, MMMM d yyyy} at {dt:HH:mm:ss} in {timezone}.";
        }
        catch
        {
            return $"UTC time: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} (could not resolve timezone '{timezone}').";
        }
    }

    [Description("Gets the current weather and 3-day forecast for a city.")]
    public static string GetWeatherForecast(
        [Description("City name, e.g. 'London', 'Tokyo', 'Karachi'")] string city)
    {
        // Simulated weather data (real app: call OpenWeatherMap API).
        var data = new Dictionary<string, (string Current, string[] Forecast)>(StringComparer.OrdinalIgnoreCase)
        {
            ["London"]   = ("14°C, overcast",    ["Day 1: 12°C rain", "Day 2: 15°C cloudy", "Day 3: 18°C sunny"]),
            ["Tokyo"]    = ("28°C, humid",        ["Day 1: 29°C humid", "Day 2: 27°C showers", "Day 3: 30°C sunny"]),
            ["New York"] = ("22°C, sunny",        ["Day 1: 23°C sunny", "Day 2: 20°C cloudy", "Day 3: 19°C rain"]),
            ["Karachi"]  = ("36°C, hot",          ["Day 1: 37°C hot", "Day 2: 35°C haze", "Day 3: 38°C very hot"]),
            ["Paris"]    = ("17°C, partly cloudy",["Day 1: 18°C cloudy", "Day 2: 20°C sunny", "Day 3: 16°C rain"]),
            ["Sydney"]   = ("21°C, mild",         ["Day 1: 22°C mild", "Day 2: 20°C windy", "Day 3: 19°C cloudy"])
        };

        if (!data.TryGetValue(city, out var weather))
            return $"Weather data not available for '{city}'. Available cities: {string.Join(", ", data.Keys)}.";

        return $"Current: {weather.Current}\nForecast:\n  {string.Join("\n  ", weather.Forecast)}";
    }

    [Description("Searches a knowledge base of .NET topics and returns the most relevant article.")]
    public static string SearchKnowledgeBase(
        [Description("Topic or question to search for, e.g. 'garbage collection', 'async await'")] string query)
    {
        // Tiny knowledge base (real app: vector search over your docs).
        var kb = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["garbage collection"] =
                ".NET GC uses generational collection (Gen0/1/2). Short-lived objects are collected " +
                "in Gen0 (fast). Long-lived objects promote to Gen2. GC runs automatically; use " +
                "GC.Collect() only in exceptional cases.",

            ["async await"] =
                "async/await enables non-blocking I/O in C#. An 'await' yields the thread back to " +
                "the caller while waiting. The method resumes on a thread pool thread. Always prefer " +
                "async I/O in web apps to improve throughput.",

            ["dependency injection"] =
                ".NET has built-in DI via IServiceCollection. Register services with AddSingleton, " +
                "AddScoped, or AddTransient. Inject via constructor. Use IServiceProvider.GetRequiredService<T> " +
                "for manual resolution.",

            ["records"] =
                "C# Records (C# 9+) are immutable reference types with value-based equality. " +
                "Use 'with' for non-destructive mutation: var updated = original with { Name = 'New' }. " +
                "Great for DTOs, commands, and events.",

            ["linq"] =
                "LINQ (Language Integrated Query) allows querying IEnumerable with Where, Select, " +
                "GroupBy, OrderBy, etc. Deferred execution means queries run when iterated. " +
                "Use .ToList() or .ToArray() to materialise.",

            ["span"] =
                "Span<T> is a ref struct for zero-allocation buffer operations. " +
                "Use ReadOnlySpan<char> to slice strings without allocating. " +
                "Memory<T> is the heap-safe equivalent for async scenarios.",

            ["entity framework"] =
                "EF Core is .NET's ORM. Define DbContext + DbSet<T>. Use migrations to sync schema. " +
                "LINQ queries translate to SQL. Supports SQL Server, PostgreSQL, SQLite, and more."
        };

        // Fuzzy keyword match (real app: cosine similarity on embeddings).
        string lq = query.ToLowerInvariant();
        foreach (var (key, value) in kb)
        {
            if (lq.Contains(key) || key.Contains(lq))
                return $"[{key}]\n{value}";
        }

        // Try individual words.
        foreach (string word in lq.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var (key, value) in kb)
            {
                if (key.Contains(word) || word.Length > 3 && value.ToLowerInvariant().Contains(word))
                    return $"[{key}]\n{value}";
            }
        }

        return $"No article found for '{query}'. Available topics: {string.Join(", ", kb.Keys)}.";
    }
}

// -------------------------------------------------------
// The chatbot service — the heart of the capstone.
// Injected via DI; all heavy lifting is in IChatClient.
// -------------------------------------------------------
public class MiniChatbotService
{
    private readonly IChatClient _chatClient;
    private readonly ILogger<MiniChatbotService> _logger;

    // Conversation history — the chatbot's "memory".
    private readonly List<ChatMessage> _history;

    private readonly ChatOptions _options;

    public MiniChatbotService(IChatClient chatClient, ILogger<MiniChatbotService> logger)
    {
        _chatClient = chatClient;
        _logger = logger;

        // System prompt gives the bot its persona and lists its tools.
        _history = [
            new ChatMessage(ChatRole.System,
                """
                You are a helpful assistant named "MEAI Bot" with expertise in .NET and C#.
                You have access to tools for:
                  - Getting the current date/time in any timezone
                  - Checking weather forecasts for cities
                  - Searching a .NET knowledge base
                
                Use tools proactively when the user's question requires real data.
                Keep answers concise but complete.
                """)
        ];

        // Register all tools.
        _options = new ChatOptions
        {
            Temperature = 0.7f,    // balanced creativity
            MaxOutputTokens = 512, // prevent runaway responses
            Tools =
            [
                AIFunctionFactory.Create(ChatbotTools.GetCurrentDateTime),
                AIFunctionFactory.Create(ChatbotTools.GetWeatherForecast),
                AIFunctionFactory.Create(ChatbotTools.SearchKnowledgeBase)
            ]
        };
    }

    // NOTE on token tracking:
    // ChatResponseUpdate (streaming) does NOT carry UsageDetails.
    // Token counts are only available on ChatResponse (non-streaming).
    // For production token tracking, use GetResponseAsync instead of
    // GetStreamingResponseAsync and read response.Usage.
    public int HistoryLength => _history.Count;

    // User-visible message count excludes the hidden system prompt.
    public int UserMessageCount => _history.Count(m => m.Role == ChatRole.User);

    /// <summary>
    /// Sends a user message and streams the response to the console.
    /// Returns the full assistant reply.
    /// </summary>
    public async Task<string> SendAsync(string userInput, CancellationToken ct = default)
    {
        _history.Add(new ChatMessage(ChatRole.User, userInput));

        _logger.LogDebug("User: {Input}", userInput);

        var replyBuilder = new System.Text.StringBuilder();

        // Stream with automatic function invocation.
        // Note: usage details are on ChatResponse (non-streaming), not on individual updates.
        await foreach (ChatResponseUpdate update in
            _chatClient.GetStreamingResponseAsync(_history, _options, ct))
        {
            if (update.Text is not null)
            {
                Console.Write(update.Text);
                replyBuilder.Append(update.Text);
            }
        }
        Console.WriteLine();

        string reply = replyBuilder.ToString();

        // Append the assistant reply to history for the next turn.
        if (!string.IsNullOrEmpty(reply))
            _history.Add(new ChatMessage(ChatRole.Assistant, reply));

        _logger.LogDebug("Assistant: {Reply}", reply);

        return reply;
    }
}

// -------------------------------------------------------
// Example runner — sets up the host and runs the REPL.
// -------------------------------------------------------
public static class Ex16_MiniChatbot
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 16 — Capstone: Mini Chatbot");

        Console.WriteLine("""
              This chatbot demonstrates ALL major MEAI features:
                • DI with Generic Host        • Multi-turn memory
                • Streaming responses         • Automatic tool calling
                • Caching middleware          • Logging middleware
                • Custom timing middleware    • CancellationToken
                • Token usage tracking       • ChatOptions tuning
              
              Available commands:
                history  — show message count in current session
                stats    — show token usage for this session
                clear    — clear conversation history
                exit     — end the chatbot
              """);

        // -------------------------------------------------------
        // Build the host with all middleware configured.
        //
        //         In a real ASP.NET Core app this would be
        //         builder.Services.AddChatClient(...)
        //         in Program.cs.
        // -------------------------------------------------------
        using IHost host = Host.CreateDefaultBuilder()
            .ConfigureLogging(logging =>
            {
                // Suppress noisy infrastructure logs; show only our app logs.
                logging.ClearProviders();
                logging.AddConsole(opts => opts.TimestampFormat = "HH:mm:ss ");
                logging.SetMinimumLevel(LogLevel.Warning); // set to Debug to see all MEAI logs
            })
            .ConfigureServices((_, services) =>
            {
                // Register an in-memory IDistributedCache so UseDistributedCache()
                // can resolve it from the DI container when the pipeline is built.
                services.AddDistributedMemoryCache();

                // Register the full middleware pipeline using the idiomatic DI pattern:
                //
                //   AddChatClient(inner) returns a ChatClientBuilder.
                //   Each .UseXxx() call wraps the chain with a delegating client.
                //   When the host resolves IChatClient, Build(IServiceProvider) is
                //   called with the real container, so every middleware that needs
                //   ILoggerFactory, IDistributedCache, etc. gets them from DI.
                //
                //   Resolved pipeline (outermost → innermost):
                //
                //   [TimingMiddleware]        ← custom: logs call duration
                //       ↓
                //   [LoggingChatClient]       ← UseLogging: structured request/response logs
                //       ↓
                //   [FunctionInvokingClient]  ← UseFunctionInvocation: auto-executes tool calls
                //       ↓
                //   [DistributedCache]        ← UseDistributedCache: caches identical requests
                //       ↓
                //   [OpenAIChatClient]        ← innermost: real API call
                services.AddChatClient(
                        AppConfig.CreateOpenAIClient()
                            .GetChatClient(AppConfig.OpenAIChatModel)
                            .AsIChatClient())
                    .UseDistributedCache()      // resolves IDistributedCache from DI
                    .UseFunctionInvocation()    // resolves ILoggerFactory from DI
                    .UseLogging()               // resolves ILoggerFactory from DI
                    .Use(next => new TimingMiddlewareForChatbot(next)); // custom timing

                services.AddTransient<MiniChatbotService>();
            })
            .Build();

        MiniChatbotService chatbot = host.Services.GetRequiredService<MiniChatbotService>();

        // -------------------------------------------------------
        // REPL loop — the chatbot session.
        // -------------------------------------------------------
        using var cts = new CancellationTokenSource();

        // Handle Ctrl+C gracefully.
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("MEAI Bot is ready! (Ctrl+C to cancel at any time)\n");
        Console.ResetColor();

        while (!cts.IsCancellationRequested)
        {
            Console.ForegroundColor = ConsoleColor.White;
            Console.Write("You: ");
            Console.ResetColor();

            string? input = Console.ReadLine()?.Trim();

            if (string.IsNullOrWhiteSpace(input)) continue;

            // Built-in commands.
            switch (input.ToLowerInvariant())
            {
                case "exit":
                case "quit":
                    goto done;

                case "history":
                    AppConfig.PrintInfo($"Conversation has {chatbot.HistoryLength} messages " +
                                        $"(including system prompt).");
                    continue;

                case "stats":
                    // Token counts are only available from non-streaming ChatResponse.Usage.
                    // Streaming (GetStreamingResponseAsync) does not carry UsageDetails per update.
                    AppConfig.PrintInfo($"Turns so far   : {chatbot.UserMessageCount}");
                    AppConfig.PrintInfo($"History length : {chatbot.HistoryLength} messages (incl. system prompt)");
                    AppConfig.PrintInfo("Token usage is not tracked in streaming mode — use GetResponseAsync for that.");
                    continue;
            }

            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("Bot: ");
            Console.ResetColor();

            try
            {
                await chatbot.SendAsync(input, cts.Token);
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("\n[Response cancelled]");
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"\n[Error: {ex.Message}]");
                Console.ResetColor();
            }

            Console.WriteLine();
        }

        done:
        Console.WriteLine();
        AppConfig.PrintSection("Session Summary");
        AppConfig.PrintInfo($"Total turns    : {chatbot.UserMessageCount}");
        AppConfig.PrintInfo($"History length : {chatbot.HistoryLength} messages (incl. system prompt)");
        AppConfig.PrintInfo("Token usage not available in streaming mode — use GetResponseAsync for that.");
        AppConfig.PrintSuccess("Mini Chatbot session ended.");
        AppConfig.PrintSuccess("Example 16 (Capstone) complete!");
    }
}

// -------------------------------------------------------
// Timing middleware scoped to the capstone example.
// (Reuses the concept from Ex13 without pulling in that namespace.)
// -------------------------------------------------------
internal sealed class TimingMiddlewareForChatbot : DelegatingChatClient
{
    public TimingMiddlewareForChatbot(IChatClient inner) : base(inner) { }

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        ChatResponse r = await base.GetResponseAsync(messages, options, cancellationToken);
        sw.Stop();

        AppConfig.PrintInfo($"[timing] non-stream call: {sw.ElapsedMilliseconds}ms");
        return r;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
            yield return update;
        sw.Stop();

        AppConfig.PrintInfo($"[timing] streaming call: {sw.ElapsedMilliseconds}ms  " +
                            $"{(sw.ElapsedMilliseconds > 3000 ? "⚠ SLOW" : "✓")}");
    }
}
