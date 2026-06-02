using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase4_Middleware;

// ============================================================
// EXAMPLE 13 — Custom Middleware (DelegatingChatClient)
// ============================================================
// CONCEPT:
//   Beyond the built-in middleware (logging, caching, OTEL),
//   you can create your OWN pipeline steps by inheriting from
//   DelegatingChatClient.  This is the MEAI equivalent of
//   writing a custom ASP.NET Core middleware class.
//
//   DelegatingChatClient:
//     • Has an Inner property pointing to the next client.
//     • Override GetResponseAsync / GetStreamingResponseAsync.
//     • Call InnerClient.GetResponseAsync(…) to pass through.
//     • Add logic BEFORE (pre-processing) and AFTER (post-processing).
//
//   COMMON USE CASES:
//     • Token budget enforcement   — block/warn expensive requests
//     • PII redaction              — scrub sensitive data from prompts
//     • Rate limiting              — throttle requests per user
//     • Prompt injection detection — reject suspicious inputs
//     • Audit logging              — log every exchange to a DB
//     • Response validation        — retry on nonsensical replies
//     • Cost tracking              — accumulate $ spent per request
//
// WHAT TO OBSERVE:
//   • Custom middleware is composable — stack multiple on one client.
//   • Each step can modify, block, or enrich requests/responses.
//   • The pipeline is transparent to application code.
// ============================================================

// -------------------------------------------------------
// CUSTOM MIDDLEWARE 1: TokenBudgetMiddleware
//
// Tracks cumulative token usage and blocks further calls
// once a budget is exceeded.  Prevents runaway costs.
// -------------------------------------------------------
public sealed class TokenBudgetMiddleware : DelegatingChatClient
{
    private int _totalTokensUsed;
    private readonly int _budgetTokens;

    public TokenBudgetMiddleware(IChatClient innerClient, int budgetTokens)
        : base(innerClient)
    {
        _budgetTokens = budgetTokens;
    }

    public int TokensUsed => _totalTokensUsed;

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        // Pre-check: is the budget already exhausted?
        if (_totalTokensUsed >= _budgetTokens)
            throw new InvalidOperationException(
                $"Token budget of {_budgetTokens} exceeded. " +
                $"Used: {_totalTokensUsed}. Upgrade plan or reset budget.");

        // Pass the request to the next client in the pipeline.
        ChatResponse response = await base.GetResponseAsync(messages, options, cancellationToken);

        // Post-process: update our running token total.
        if (response.Usage?.TotalTokenCount is { } used)
            Interlocked.Add(ref _totalTokensUsed, (int)used);

        return response;
    }
}

// -------------------------------------------------------
// CUSTOM MIDDLEWARE 2: PiiRedactionMiddleware
//
// Scrubs known PII patterns from outgoing prompts BEFORE
// they reach the model.  In a real app you would use a
// regex library or a dedicated PII detection service.
// -------------------------------------------------------
public sealed class PiiRedactionMiddleware : DelegatingChatClient
{
    // Simple patterns for demo purposes.
    private static readonly (string Pattern, string Replacement)[] _redactions =
    [
        (@"\b\d{3}-\d{2}-\d{4}\b",     "[SSN REDACTED]"),     // US SSN
        (@"\b\d{16}\b",                  "[CC REDACTED]"),      // Credit card
        (@"\b[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}\b", "[EMAIL REDACTED]"), // Email
        (@"\b\d{3}[-.\s]\d{3}[-.\s]\d{4}\b", "[PHONE REDACTED]") // Phone
    ];

    public PiiRedactionMiddleware(IChatClient innerClient) : base(innerClient) { }

    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        // Redact messages before passing to the model.
        var cleanedMessages = messages.Select(m =>
            m.Role == ChatRole.User
                ? new ChatMessage(m.Role, RedactText(m.Text ?? string.Empty))
                : m);

        return base.GetResponseAsync(cleanedMessages, options, cancellationToken);
    }

    private static string RedactText(string text)
    {
        foreach (var (pattern, replacement) in _redactions)
            text = System.Text.RegularExpressions.Regex.Replace(
                text, pattern, replacement,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return text;
    }
}

// -------------------------------------------------------
// CUSTOM MIDDLEWARE 3: TimingMiddleware
//
// Records how long each request takes and warns if it
// exceeds a threshold.  Useful for SLO monitoring.
// -------------------------------------------------------
public sealed class TimingMiddleware : DelegatingChatClient
{
    private readonly TimeSpan _slowThreshold;

    public TimingMiddleware(IChatClient innerClient, TimeSpan? slowThreshold = null)
        : base(innerClient)
    {
        _slowThreshold = slowThreshold ?? TimeSpan.FromSeconds(3);
    }

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        ChatResponse response = await base.GetResponseAsync(messages, options, cancellationToken);
        sw.Stop();

        // Post-process: log timing.
        Console.ForegroundColor = sw.Elapsed > _slowThreshold
            ? ConsoleColor.Red
            : ConsoleColor.DarkGray;
        Console.WriteLine($"  [Timing] Request took {sw.ElapsedMilliseconds}ms " +
                          $"{(sw.Elapsed > _slowThreshold ? "⚠ SLOW" : "✓")}");
        Console.ResetColor();

        return response;
    }
}

// -------------------------------------------------------
// EXAMPLE RUNNER
// -------------------------------------------------------
public static class Ex13_CustomMiddleware
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 13 — Custom Middleware (DelegatingChatClient)");

        var innerClient = AppConfig.CreateOpenAIClient()
            .GetChatClient(AppConfig.OpenAIChatModel)
            .AsIChatClient();

        // -------------------------------------------------------
        // DEMO A: Single custom middleware — timing
        //
        //         Wrap the inner client with TimingMiddleware.
        //         Every request now shows its duration.
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Timing middleware");

        var timingClient = new TimingMiddleware(innerClient, TimeSpan.FromSeconds(5));

        ChatResponse r1 = await timingClient.GetResponseAsync("What is 2 + 2?");
        AppConfig.PrintInfo($"Answer: {r1.Text}");

        // -------------------------------------------------------
        // DEMO B: PII redaction middleware
        //
        //         The prompt contains an email and phone number.
        //         The middleware strips them before the model sees it.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) PII redaction middleware");

        var piiClient = new PiiRedactionMiddleware(innerClient);

        string piiPrompt = "My email is john.doe@example.com and my phone is 555-123-4567. " +
                           "Can you summarise this for a customer record?";
        AppConfig.PrintInfo($"Original prompt : {piiPrompt}");

        // The model will see "[EMAIL REDACTED]" and "[PHONE REDACTED]".
        ChatResponse r2 = await piiClient.GetResponseAsync(piiPrompt);
        AppConfig.PrintInfo($"Model response  : {r2.Text}");

        // -------------------------------------------------------
        // DEMO C: Token budget enforcement
        //
        //         Allow 500 total tokens.  After the budget runs out,
        //         further calls throw an exception.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Token budget middleware");

        var budgetClient = new TokenBudgetMiddleware(innerClient, budgetTokens: 500);

        try
        {
            for (int i = 1; i <= 5; i++)
            {
                ChatResponse r = await budgetClient.GetResponseAsync(
                    $"Write a short paragraph about software quality — attempt {i}.");
                AppConfig.PrintInfo($"Call {i}: {budgetClient.TokensUsed} tokens used so far.");
            }
        }
        catch (InvalidOperationException ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"  Blocked: {ex.Message}");
            Console.ResetColor();
        }

        // -------------------------------------------------------
        // DEMO D: Composed pipeline — all three middleware stacked
        //
        //         Middleware is applied OUTERMOST FIRST.
        //         Request flow: TimingMiddleware → PiiMiddleware → BudgetMiddleware → Model
        //         Response flow: Model → BudgetMiddleware → PiiMiddleware → TimingMiddleware
        // -------------------------------------------------------
        AppConfig.PrintSection("D) Stacked pipeline: Timing → PII → Budget → Model");

        // You can also use ChatClientBuilder for cleaner composition:
        IChatClient stackedClient = new ChatClientBuilder(innerClient)
            .Use(next => new TokenBudgetMiddleware(next, 1000))
            .Use(next => new PiiRedactionMiddleware(next))
            .Use(next => new TimingMiddleware(next))
            .Build();

        string stackedPrompt = "My SSN is 123-45-6789. What should I know about .NET security?";
        AppConfig.PrintInfo($"Sending: {stackedPrompt}");

        ChatResponse stackedResponse = await stackedClient.GetResponseAsync(stackedPrompt);
        AppConfig.PrintInfo($"Response: {stackedResponse.Text?[..Math.Min(120, stackedResponse.Text?.Length ?? 0)]}...");

        AppConfig.PrintSuccess("Example 13 complete!");
        AppConfig.PrintInfo("Key takeaway: DelegatingChatClient is the power pattern for custom pipeline steps.");
    }
}
