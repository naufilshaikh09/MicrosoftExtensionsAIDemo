using Microsoft.Extensions.Configuration;
using OpenAI;

namespace MicrosoftExtensionsAIDemo.Config;

// ============================================================
// AppConfig — Centralised configuration helper
// ============================================================
// PURPOSE:
//   Reads AI provider settings from appsettings.json and/or
//   environment variables.  All examples obtain their IChatClient
//   or IEmbeddingGenerator through this class so that your API
//   key lives in one place, never in example code.
//
// PRIORITY ORDER (highest → lowest):
//   1. Environment variable  (e.g. OPENAI_API_KEY)
//   2. appsettings.json      (AI:OpenAI:ApiKey)
//
// QUICK START:
//   Option A — set env var:   export OPENAI_API_KEY=sk-...
//   Option B — edit appsettings.json and fill in your key.
// ============================================================

public static class AppConfig
{
    // -------------------------------------------------------
    // IConfiguration is built once and reused across all calls.
    // AddJsonFile loads appsettings.json from the output directory.
    // AddEnvironmentVariables lets env vars override JSON values.
    // -------------------------------------------------------
    private static readonly IConfiguration _config = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
        .AddEnvironmentVariables()          // env vars win over JSON
        .Build();

    // -------------------------------------------------------
    // OpenAI settings
    // -------------------------------------------------------

    /// <summary>
    /// OpenAI API key.  Reads OPENAI_API_KEY env var first,
    /// then falls back to AI:OpenAI:ApiKey in appsettings.json.
    /// </summary>
    public static string OpenAIApiKey =>
        Environment.GetEnvironmentVariable("OPENAI_API_KEY")
        ?? _config["AI:OpenAI:ApiKey"]
        ?? throw new InvalidOperationException(
            "OpenAI API key not found. " +
            "Set the OPENAI_API_KEY environment variable or add AI:OpenAI:ApiKey to appsettings.json.");

    /// <summary>Chat model name, e.g. "gpt-4o-mini".</summary>
    public static string OpenAIChatModel =>
        _config["AI:OpenAI:ChatModel"] ?? "gpt-4o-mini";

    /// <summary>Embedding model name, e.g. "text-embedding-3-small".</summary>
    public static string OpenAIEmbeddingModel =>
        _config["AI:OpenAI:EmbeddingModel"] ?? "text-embedding-3-small";

    // -------------------------------------------------------
    // Azure OpenAI settings
    // -------------------------------------------------------

    public static string AzureOpenAIEndpoint =>
        Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT")
        ?? _config["AI:AzureOpenAI:Endpoint"]
        ?? throw new InvalidOperationException("Azure OpenAI endpoint not configured.");

    public static string AzureOpenAIApiKey =>
        Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY")
        ?? _config["AI:AzureOpenAI:ApiKey"]
        ?? throw new InvalidOperationException("Azure OpenAI API key not configured.");

    public static string AzureChatDeployment =>
        _config["AI:AzureOpenAI:ChatDeployment"] ?? "gpt-4o-mini";

    // -------------------------------------------------------
    // Ollama settings  (local, no API key required)
    // -------------------------------------------------------

    /// <summary>Base URL for the local Ollama server.</summary>
    public static string OllamaBaseUrl =>
        _config["AI:Ollama:BaseUrl"] ?? "http://localhost:11434";

    /// <summary>Ollama chat model, e.g. "llama3.2".</summary>
    public static string OllamaChatModel =>
        _config["AI:Ollama:ChatModel"] ?? "llama3.2";

    /// <summary>Ollama embedding model, e.g. "nomic-embed-text".</summary>
    public static string OllamaEmbeddingModel =>
        _config["AI:Ollama:EmbeddingModel"] ?? "nomic-embed-text";

    // -------------------------------------------------------
    // Factory helper — creates a ready-to-use OpenAI client.
    // Every example calls this instead of constructing clients
    // manually, keeping boilerplate out of the learning code.
    // -------------------------------------------------------

    /// <summary>
    /// Creates a plain <see cref="OpenAIClient"/> using the
    /// configured API key.  Provider adapters (.AsIChatClient(),
    /// .AsIEmbeddingGenerator()) are applied in each example so
    /// you can see exactly what middleware is being added.
    /// </summary>
    public static OpenAIClient CreateOpenAIClient() =>
        new OpenAIClient(OpenAIApiKey);

    // -------------------------------------------------------
    // Console helpers used by examples
    // -------------------------------------------------------

    public static void PrintHeader(string title)
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine(new string('═', 60));
        Console.WriteLine($"  {title}");
        Console.WriteLine(new string('═', 60));
        Console.ResetColor();
        Console.WriteLine();
    }

    public static void PrintSection(string label)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"\n── {label} ──");
        Console.ResetColor();
    }

    public static void PrintSuccess(string message)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"✓ {message}");
        Console.ResetColor();
    }

    public static void PrintInfo(string message)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"  {message}");
        Console.ResetColor();
    }
}
