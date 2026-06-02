using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase1_Foundation;

// ============================================================
// EXAMPLE 01 — Basic Chat with IChatClient
// ============================================================
// CONCEPT:
//   IChatClient is the core abstraction in Microsoft.Extensions.AI.
//   Think of it like ILogger for logging or IHttpClientFactory for
//   HTTP — it is a unified interface that works with ANY AI provider
//   (OpenAI, Azure OpenAI, Ollama, Anthropic, etc.) without you
//   changing your application code.
//
// KEY TYPES USED:
//   • IChatClient          — the main interface for chat interactions
//   • ChatMessage          — a single message with a role and content
//   • ChatRole             — System, User, or Assistant
//   • ChatResponse         — the model's reply (non-streaming)
//   • ChatResponseMessage  — the actual message inside a ChatResponse
//
// WHAT TO OBSERVE:
//   • The same IChatClient API works regardless of which provider
//     you swap in (see comments at the bottom of this file).
//   • Usage statistics (token counts) come back on every response.
// ============================================================

public static class Ex01_BasicChat
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 01 — Basic Chat with IChatClient");

        // -------------------------------------------------------
        // STEP 1: Create the provider-specific client, then wrap it
        //         with .AsIChatClient() to get IChatClient.
        //
        //         The OpenAI SDK returns an OpenAI.Chat.ChatClient.
        //         Calling .AsIChatClient() adapts it to IChatClient so
        //         ALL downstream code is provider-agnostic.
        // -------------------------------------------------------
        IChatClient chatClient = AppConfig.CreateOpenAIClient()
            .GetChatClient(AppConfig.OpenAIChatModel)  // OpenAI.Chat.ChatClient
            .AsIChatClient();                           // wrapped as IChatClient

        // --- ALTERNATIVE: Ollama (local, no API key needed) ---
        // IChatClient chatClient = new OllamaApiClient(
        //     new Uri(AppConfig.OllamaBaseUrl), AppConfig.OllamaChatModel);

        // -------------------------------------------------------
        // STEP 2: Build the message list.
        //
        //         A conversation is a list of ChatMessage objects.
        //         ChatRole.System  — sets the AI's persona/instructions
        //         ChatRole.User    — the human's turn
        //         ChatRole.Assistant — the model's previous replies
        // -------------------------------------------------------
        var messages = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System,
                "You are a helpful .NET assistant. Keep answers concise and beginner-friendly."),

            new ChatMessage(ChatRole.User,
                "What is Microsoft.Extensions.AI and why should .NET developers use it?")
        };

        AppConfig.PrintSection("Sending request to model...");
        AppConfig.PrintInfo($"Model : {AppConfig.OpenAIChatModel}");
        AppConfig.PrintInfo($"User  : {messages[1].Text}");

        // -------------------------------------------------------
        // STEP 3: Call GetResponseAsync to get the full response.
        //
        //         This waits for the entire reply before returning.
        //         For token-by-token streaming, see Ex02_Streaming.
        //
        //         ChatResponse contains:
        //           .Text          — convenience string: last assistant message text
        //           .Messages      — full IList<ChatMessage> (use for tool-call responses)
        //           .Usage         — input/output token counts
        //           .FinishReason  — why the model stopped
        // -------------------------------------------------------
        ChatResponse response = await chatClient.GetResponseAsync(messages);

        AppConfig.PrintSection("Model Response");
        Console.WriteLine(response.Text);

        // -------------------------------------------------------
        // STEP 4: Inspect usage details.
        //
        //         UsageDetails tracks token consumption.
        //         Monitoring this in production helps control costs.
        // -------------------------------------------------------
        if (response.Usage is { } usage)
        {
            AppConfig.PrintSection("Token Usage");
            AppConfig.PrintInfo($"Input  tokens : {usage.InputTokenCount}");
            AppConfig.PrintInfo($"Output tokens : {usage.OutputTokenCount}");
            AppConfig.PrintInfo($"Total  tokens : {usage.TotalTokenCount}");
        }

        // -------------------------------------------------------
        // STEP 5: Convenience overload — pass a plain string.
        //
        //         You don't always need to build the message list
        //         manually.  IChatClient has extension methods that
        //         accept a plain string for quick queries.
        // -------------------------------------------------------
        AppConfig.PrintSection("Quick string overload");
        ChatResponse quickResponse = await chatClient.GetResponseAsync(
            "In one sentence: what is the purpose of ChatRole.System?");
        Console.WriteLine(quickResponse.Text);

        AppConfig.PrintSuccess("Example 01 complete!");
    }
}
