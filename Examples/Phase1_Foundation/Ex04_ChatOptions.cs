using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase1_Foundation;

// ============================================================
// EXAMPLE 04 — ChatOptions: Tuning Model Behaviour
// ============================================================
// CONCEPT:
//   Every AI model exposes "knobs" that let you control HOW it
//   generates text.  Microsoft.Extensions.AI standardises these
//   across all providers through the ChatOptions class.
//
//   KEY PARAMETERS:
//   • Temperature     — randomness (0 = deterministic, 1 = creative)
//   • MaxOutputTokens — cap on response length (cost & latency)
//   • TopP            — nucleus sampling (alternative to Temperature)
//   • StopSequences   — tokens that stop generation early
//   • FrequencyPenalty / PresencePenalty — discourage repetition
//   • Seed            — reproducibility for testing
//   • AdditionalProperties — provider-specific extras not in the standard
//
// WHAT TO OBSERVE:
//   • Low  temperature → short, predictable, factual
//   • High temperature → varied, "creative" (sometimes wrong!)
//   • StopSequences let you bound the output format
// ============================================================

public static class Ex04_ChatOptions
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 04 — ChatOptions: Tuning Model Behaviour");

        IChatClient chatClient = AppConfig.CreateOpenAIClient()
            .GetChatClient(AppConfig.OpenAIChatModel)
            .AsIChatClient();

        const string prompt = "Give me a creative tagline for a C# library called 'FluentBuilder'.";

        // -------------------------------------------------------
        // DEMO A: Low temperature — deterministic / factual
        //
        //         Temperature = 0 means the model always picks the
        //         highest-probability token.  Run it twice and you
        //         get nearly identical output.  Best for:
        //           - Classification tasks
        //           - Extraction / summarisation
        //           - Code generation that must be correct
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Low temperature (0.1) — deterministic");

        var lowTempOptions = new ChatOptions
        {
            Temperature = 0.1f,      // almost no randomness
            MaxOutputTokens = 60     // short answer only
        };

        for (int i = 1; i <= 2; i++)
        {
            ChatResponse r = await chatClient.GetResponseAsync(prompt, lowTempOptions);
            AppConfig.PrintInfo($"Run {i}: {r.Text}");
        }

        // -------------------------------------------------------
        // DEMO B: High temperature — creative / varied
        //
        //         Temperature = 1.0 gives the model more freedom to
        //         pick lower-probability tokens, producing variety.
        //         Run it twice to see different results each time.
        //         Best for:
        //           - Brainstorming
        //           - Marketing copy
        //           - Creative writing
        // -------------------------------------------------------
        AppConfig.PrintSection("B) High temperature (1.0) — creative");

        var highTempOptions = new ChatOptions
        {
            Temperature = 1.0f,
            MaxOutputTokens = 60
        };

        for (int i = 1; i <= 2; i++)
        {
            ChatResponse r = await chatClient.GetResponseAsync(prompt, highTempOptions);
            AppConfig.PrintInfo($"Run {i}: {r.Text}");
        }

        // -------------------------------------------------------
        // DEMO C: MaxOutputTokens — capping response length
        //
        //         This controls both latency AND cost.  Set it just
        //         above what you expect to receive.  The model will
        //         stop mid-sentence if it hits the limit; check
        //         response.FinishReason to detect a truncated reply.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) MaxOutputTokens = 20 — capped length");

        var shortOptions = new ChatOptions { MaxOutputTokens = 20 };
        ChatResponse shortResponse = await chatClient.GetResponseAsync(
            "Explain the history of C# in detail.", shortOptions);

        AppConfig.PrintInfo($"Response  : {shortResponse.Text}");
        AppConfig.PrintInfo($"FinishReason : {shortResponse.FinishReason}");
        // If FinishReason == "length", the output was cut off.

        // -------------------------------------------------------
        // DEMO D: StopSequences — stop on a specific token
        //
        //         Useful when you want structured output delimited
        //         by a known token (e.g., "END", "\n\n", "```").
        //         The model stops generating AS SOON as it produces
        //         one of the stop sequences.
        // -------------------------------------------------------
        AppConfig.PrintSection("D) StopSequences — stop at 'END'");

        var stopOptions = new ChatOptions
        {
            StopSequences = ["END"],
            Temperature = 0.3f
        };

        ChatResponse stopResponse = await chatClient.GetResponseAsync(
            "List two C# features, then write 'END'.", stopOptions);

        AppConfig.PrintInfo($"Response: {stopResponse.Text}");

        // -------------------------------------------------------
        // DEMO E: FrequencyPenalty — reduce word repetition
        //
        //         Values between 0 and 2.  Higher values penalise
        //         tokens that have already appeared, making the
        //         output more varied and less repetitive.
        // -------------------------------------------------------
        AppConfig.PrintSection("E) FrequencyPenalty = 1.5 — reduce repetition");

        var penaltyOptions = new ChatOptions
        {
            FrequencyPenalty = 1.5f,
            MaxOutputTokens = 80
        };

        ChatResponse penaltyResponse = await chatClient.GetResponseAsync(
            "Write a short paragraph about clouds using varied vocabulary.", penaltyOptions);

        Console.WriteLine(penaltyResponse.Text);

        // -------------------------------------------------------
        // DEMO F: Seed — reproducible outputs for testing
        //
        //         When Seed is set and Temperature is low, you get
        //         deterministic results. This is invaluable for tests.
        //         Note: not all providers honour this parameter.
        // -------------------------------------------------------
        AppConfig.PrintSection("F) Seed = 42 — reproducible output");

        var seedOptions = new ChatOptions
        {
            Seed = 42,
            Temperature = 0.0f,
            MaxOutputTokens = 30
        };

        for (int i = 1; i <= 2; i++)
        {
            ChatResponse r = await chatClient.GetResponseAsync(
                "Name a random colour.", seedOptions);
            AppConfig.PrintInfo($"Run {i}: {r.Text}");
        }
        // Both runs should produce the same colour.

        AppConfig.PrintSuccess("Example 04 complete!");
    }
}
