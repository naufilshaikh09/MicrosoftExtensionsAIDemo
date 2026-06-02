using MicrosoftExtensionsAIDemo.Config;
using MicrosoftExtensionsAIDemo.Examples.Phase1_Foundation;
using MicrosoftExtensionsAIDemo.Examples.Phase2_AdvancedChat;
using MicrosoftExtensionsAIDemo.Examples.Phase3_Embeddings;
using MicrosoftExtensionsAIDemo.Examples.Phase4_Middleware;
using MicrosoftExtensionsAIDemo.Examples.Phase5_DI_Testing;
using MicrosoftExtensionsAIDemo.Examples.Phase6_Capstone;

// ============================================================
// Microsoft.Extensions.AI — Comprehensive Learning Project
// ============================================================
// SETUP:
//   1. Set your API key: export OPENAI_API_KEY=sk-...
//      OR edit appsettings.json in the project root.
//   2. Run: dotnet run
//   3. Choose an example number from the menu.
//
// LEARNING PATH: Start at 01 and work through to 16.
// ============================================================

Console.OutputEncoding = System.Text.Encoding.UTF8;

while (true)
{
    PrintMenu();

    Console.Write("Enter number (1-16) or Q to quit: ");
    string? input = Console.ReadLine()?.Trim().ToUpperInvariant();

    if (input is "Q" or "QUIT" or "EXIT") break;

    if (!int.TryParse(input, out int choice))
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("  Invalid input. Enter 1–16 or Q.");
        Console.ResetColor();
        continue;
    }

    try
    {
        await RunExample(choice);
    }
    catch (InvalidOperationException ex) when (ex.Message.Contains("API key") || ex.Message.Contains("not configured"))
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\n  Configuration error: {ex.Message}");
        Console.WriteLine("  → Set the OPENAI_API_KEY environment variable or edit appsettings.json.");
        Console.ResetColor();
    }
    catch (Exception ex)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"\n  Error: {ex.GetType().Name}: {ex.Message}");
        Console.ResetColor();
    }

    Console.WriteLine("\nPress any key to return to menu...");
    Console.ReadKey(intercept: true);
}

Console.WriteLine("\nGoodbye! Keep building with Microsoft.Extensions.AI.\n");
return;

// ────────────────────────────────────────────────────────────
static void PrintMenu()
{
    Console.Clear();
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine("""
        ╔══════════════════════════════════════════════════════════╗
        ║      Microsoft.Extensions.AI  —  Learning Project        ║
        ╚══════════════════════════════════════════════════════════╝
        """);
    Console.ResetColor();

    Section("Phase 1 — Foundation");
    Item("01", "Basic Chat",               "IChatClient, first request/response");
    Item("02", "Streaming Responses",       "GetStreamingResponseAsync, live tokens");
    Item("03", "Multi-Turn Conversations",  "Chat history, session memory");
    Item("04", "ChatOptions",              "Temperature, MaxTokens, TopP, Seed");

    Section("Phase 2 — Advanced Chat");
    Item("05", "Structured Output",        "GetResponseAsync<T>, typed responses");
    Item("06", "Multi-Modal",              "DataContent, UriContent, image analysis");
    Item("07", "Function Calling",         "AIFunction, manual tool dispatch loop");

    Section("Phase 3 — Embeddings");
    Item("08", "Basic Embeddings",         "IEmbeddingGenerator, cosine similarity");
    Item("09", "Semantic Search",          "In-memory vector store + RAG demo");

    Section("Phase 4 — Middleware Pipeline");
    Item("10", "Logging Middleware",       "UseLogging + auto function invocation");
    Item("11", "Caching Middleware",       "UseDistributedCache, cache hits/misses");
    Item("12", "OpenTelemetry",            "UseOpenTelemetry, traces + metrics");
    Item("13", "Custom Middleware",        "DelegatingChatClient, PII, budget, timing");

    Section("Phase 5 — DI & Testing");
    Item("14", "Dependency Injection",     "AddChatClient, keyed services, lifetime");
    Item("15", "Mock Testing",             "FakeChatClient, unit tests, error cases");

    Section("Phase 6 — Capstone");
    Item("16", "Mini Chatbot ★",           "DI + tools + cache + OTEL combined");

    Console.WriteLine();
}

static void Section(string label)
{
    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine($"\n  ── {label} " + new string('─', Math.Max(0, 45 - label.Length)));
    Console.ResetColor();
}

static void Item(string num, string name, string desc)
{
    Console.ForegroundColor = ConsoleColor.White;
    Console.Write($"  [{num}] ");
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.Write($"{name,-32}");
    Console.ForegroundColor = ConsoleColor.DarkGray;
    Console.WriteLine(desc);
    Console.ResetColor();
}

// ────────────────────────────────────────────────────────────
static Task RunExample(int choice) => choice switch
{
    1  => Ex01_BasicChat.RunAsync(),
    2  => Ex02_Streaming.RunAsync(),
    3  => Ex03_MultiTurnChat.RunAsync(),
    4  => Ex04_ChatOptions.RunAsync(),
    5  => Ex05_StructuredOutput.RunAsync(),
    6  => Ex06_MultiModal.RunAsync(),
    7  => Ex07_FunctionCalling.RunAsync(),
    8  => Ex08_BasicEmbeddings.RunAsync(),
    9  => Ex09_SemanticSearch.RunAsync(),
    10 => Ex10_LoggingMiddleware.RunAsync(),
    11 => Ex11_CachingMiddleware.RunAsync(),
    12 => Ex12_OpenTelemetry.RunAsync(),
    13 => Ex13_CustomMiddleware.RunAsync(),
    14 => Ex14_DependencyInjection.RunAsync(),
    15 => Ex15_MockTesting.RunAsync(),
    16 => Ex16_MiniChatbot.RunAsync(),
    _  => Task.Run(() =>
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"  No example #{choice}. Enter 1–16.");
        Console.ResetColor();
    })
};
