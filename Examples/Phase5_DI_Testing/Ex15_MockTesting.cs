using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase5_DI_Testing;

// ============================================================
// EXAMPLE 15 — Unit Testing with Mock IChatClient
// ============================================================
// CONCEPT:
//   One of the biggest advantages of the IChatClient abstraction
//   is TESTABILITY.  Because your services depend on the interface
//   (not a concrete OpenAI class), you can inject a fake/mock
//   implementation in tests that:
//     • Returns deterministic, controlled responses
//     • Never makes real API calls (fast, free, offline)
//     • Can simulate errors and edge cases
//
//   This example demonstrates three ways to mock IChatClient:
//     A) Manual mock class — full control, educational
//     B) .NET's built-in generic mock helper
//     C) Integration with DI for service-level testing
//
//   In production you would use Moq, NSubstitute, or the
//   TestChatClient that ships with Microsoft.Extensions.AI.Testing.
//
// WHAT TO OBSERVE:
//   • Tests run instantly — no network, no API key needed.
//   • You can assert exactly what messages were sent.
//   • Error-handling code can be tested by returning errors.
// ============================================================

// -------------------------------------------------------
// A simple service to test (pretend this is in your app).
// -------------------------------------------------------
public class AiTranslationService
{
    private readonly IChatClient _client;

    public AiTranslationService(IChatClient client) => _client = client;

    public async Task<string> TranslateAsync(string text, string targetLanguage)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Text cannot be empty.", nameof(text));

        ChatResponse response = await _client.GetResponseAsync(
        [
            new ChatMessage(ChatRole.System,
                $"You are a translator. Translate the following text to {targetLanguage}. " +
                "Return ONLY the translation, no explanations."),
            new ChatMessage(ChatRole.User, text)
        ]);

        return response.Text ?? string.Empty;
    }

    public async Task<bool> IsPositiveSentimentAsync(string text)
    {
        ChatResponse response = await _client.GetResponseAsync(
            $"Is the sentiment of this text positive? Answer only 'yes' or 'no': \"{text}\"");

        return response.Text?.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase) ?? false;
    }
}

// -------------------------------------------------------
// MOCK 1: Manual fake IChatClient
//
// Implements IChatClient directly.  Returns scripted
// responses based on the messages it receives.
// Great for learning — no extra libraries needed.
// -------------------------------------------------------
public class FakeChatClient : IChatClient
{
    // Captures what was sent so tests can assert on it.
    public List<IEnumerable<ChatMessage>> RecordedCalls { get; } = [];

    // Queue of responses to return in order.
    private readonly Queue<string> _responses;

    public FakeChatClient(params string[] responses)
    {
        _responses = new Queue<string>(responses.Length > 0 ? responses : ["Default fake response."]);
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        // Record the call for assertion.
        RecordedCalls.Add(messages.ToList());

        // Return next scripted response.
        string text = _responses.Count > 0 ? _responses.Dequeue() : "No more scripted responses.";

        var response = new ChatResponse(new ChatMessage(ChatRole.Assistant, text))
        {
            Usage = new UsageDetails { InputTokenCount = 10, OutputTokenCount = 5, TotalTokenCount = 15 }
        };

        return Task.FromResult(response);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        RecordedCalls.Add(messages.ToList());
        return AsyncEnumerableFromString(_responses.Count > 0 ? _responses.Dequeue() : "Streamed response.");
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> AsyncEnumerableFromString(string text)
    {
        yield return new ChatResponseUpdate(ChatRole.Assistant, text);
        await Task.CompletedTask;
    }

    // IChatClient requires GetService for service location (used by middleware).
    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}

// -------------------------------------------------------
// MOCK 2: Error-simulating fake
//
// Throws exceptions to test your error-handling logic.
// -------------------------------------------------------
public class ErrorChatClient : IChatClient
{
    private readonly Exception _exception;

    public ErrorChatClient(Exception exception) => _exception = exception;

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Task.FromException<ChatResponse>(_exception);

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
        throw _exception;

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}

public static class Ex15_MockTesting
{
    // -------------------------------------------------------
    // Test helpers — in a real project these would be xUnit/NUnit
    // test methods.  Here they are plain methods for demo clarity.
    // -------------------------------------------------------

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"  ✗ FAIL: {message}");
            Console.ResetColor();
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"  ✓ PASS: {message}");
            Console.ResetColor();
        }
    }

    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 15 — Unit Testing with Mock IChatClient");

        // -------------------------------------------------------
        // DEMO A: Testing happy-path translation
        //
        //         Inject FakeChatClient that returns known translations.
        //         No API call is made.
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Happy-path tests — scripted responses");

        var fake = new FakeChatClient("Hola mundo", "Bonjour le monde", "Ciao mondo");
        var service = new AiTranslationService(fake);

        string spanish = await service.TranslateAsync("Hello world", "Spanish");
        Assert(spanish == "Hola mundo", $"Spanish translation == 'Hola mundo' (got '{spanish}')");

        string french = await service.TranslateAsync("Hello world", "French");
        Assert(french == "Bonjour le monde", $"French translation == 'Bonjour le monde' (got '{french}')");

        // The fake recorded both calls.
        Assert(fake.RecordedCalls.Count == 2, "Service made 2 chat calls");

        // -------------------------------------------------------
        // DEMO B: Asserting on what was SENT to the model
        //
        //         Verify that the service builds the right prompt.
        //         This is "behaviour verification" — testing that
        //         your code sends the correct messages.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Verify messages sent to the model");

        var inspectorFake = new FakeChatClient("Hola");
        var inspectedService = new AiTranslationService(inspectorFake);

        await inspectedService.TranslateAsync("Hello", "Spanish");

        var sentMessages = inspectorFake.RecordedCalls[0].ToList();

        Assert(sentMessages.Count == 2, "Prompt contains 2 messages (system + user)");
        Assert(sentMessages[0].Role == ChatRole.System, "First message is System");
        Assert(sentMessages[1].Role == ChatRole.User, "Second message is User");
        Assert(sentMessages[1].Text?.Contains("Hello") == true, "User message contains 'Hello'");
        Assert(sentMessages[0].Text?.Contains("Spanish") == true, "System message mentions target language");

        // -------------------------------------------------------
        // DEMO C: Testing validation logic — empty input
        //
        //         The service should throw before calling the model.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Validation tests — input guards");

        var validationFake = new FakeChatClient("should not be called");
        var validationService = new AiTranslationService(validationFake);

        try
        {
            await validationService.TranslateAsync("", "French");
            Assert(false, "Should have thrown ArgumentException");
        }
        catch (ArgumentException)
        {
            Assert(true, "Throws ArgumentException for empty input");
        }

        Assert(validationFake.RecordedCalls.Count == 0, "Model was NOT called for empty input");

        // -------------------------------------------------------
        // DEMO D: Testing error handling — API failure
        //
        //         Simulate a network error or API rate-limit.
        //         Verify your service handles it gracefully.
        // -------------------------------------------------------
        AppConfig.PrintSection("D) Error handling — simulated API failure");

        var apiError = new HttpRequestException("429 Too Many Requests");
        var errorClient = new ErrorChatClient(apiError);
        var errorService = new AiTranslationService(errorClient);

        try
        {
            await errorService.TranslateAsync("Hello", "Spanish");
            Assert(false, "Should have propagated the exception");
        }
        catch (HttpRequestException ex) when (ex.Message.Contains("429"))
        {
            Assert(true, "HttpRequestException propagated correctly");
        }

        // -------------------------------------------------------
        // DEMO E: Sentiment — testing boolean result logic
        // -------------------------------------------------------
        AppConfig.PrintSection("E) Boolean result logic — sentiment analysis");

        var sentimentFake = new FakeChatClient("yes", "no", "YES", "No");
        var sentimentService = new AiTranslationService(sentimentFake);

        // Re-use the same IChatClient in a sentiment service.
        // (We'd normally have a SentimentService for this.)
        var sentimentClient1 = new FakeChatClient("yes");
        var sent1 = new AiTranslationService(sentimentClient1);

        // We can't call IsPositiveSentimentAsync via AiTranslationService directly.
        // Create a dedicated fake for the method.
        var positiveClient = new FakeChatClient("yes");
        var negativeClient = new FakeChatClient("no");
        var positiveService = new AiTranslationService(positiveClient);
        var negativeService = new AiTranslationService(negativeClient);

        bool isPositive = await positiveService.IsPositiveSentimentAsync("I love this product!");
        Assert(isPositive, "Positive sentiment detected for 'I love this product!'");

        bool isNegative = await negativeService.IsPositiveSentimentAsync("This is terrible.");
        Assert(!isNegative, "Negative sentiment NOT detected as positive");

        // -------------------------------------------------------
        // DEMO F: DI-based testing — register mock in container
        //
        //         The proper production pattern: override the IChatClient
        //         registration in tests with a fake.
        // -------------------------------------------------------
        AppConfig.PrintSection("F) DI-based testing — override registration");

        var services = new ServiceCollection();
        services.AddLogging();

        // In tests: register the FAKE instead of the real client.
        services.AddSingleton<IChatClient>(new FakeChatClient(
            "DI-injected fake response"));

        // Register the service under test.
        services.AddTransient<AiTranslationService>();

        ServiceProvider sp = services.BuildServiceProvider();
        var diService = sp.GetRequiredService<AiTranslationService>();

        string result = await diService.TranslateAsync("Test", "German");
        Assert(result == "DI-injected fake response", "DI-resolved service uses the mock client");

        AppConfig.PrintSuccess("Example 15 complete!");
        AppConfig.PrintInfo("All tests used fake clients — no API calls, no API key needed.");
    }
}
