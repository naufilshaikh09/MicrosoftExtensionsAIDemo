using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase1_Foundation;

// ============================================================
// EXAMPLE 02 — Streaming Responses
// ============================================================
// CONCEPT:
//   Large language models generate text token-by-token.
//   GetStreamingResponseAsync lets you display each token as it
//   arrives — exactly like you see on chat.openai.com — rather
//   than waiting for the full response.  This dramatically
//   improves perceived responsiveness in real applications.
//
// KEY TYPES USED:
//   • IAsyncEnumerable<ChatResponseUpdate>  — stream of chunks
//   • ChatResponseUpdate                    — a single streamed chunk
//   • ChatResponseUpdate.Text               — the text fragment in a chunk
//
// WHAT TO OBSERVE:
//   • Text appears character-by-character/word-by-word in the console.
//   • The stream is an IAsyncEnumerable, so you use "await foreach".
//   • Usage info is typically only available in the LAST chunk.
// ============================================================

public static class Ex02_Streaming
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 02 — Streaming Responses");

        // Same IChatClient setup as Ex01.
        IChatClient chatClient = AppConfig.CreateOpenAIClient()
            .GetChatClient(AppConfig.OpenAIChatModel)
            .AsIChatClient();

        // -------------------------------------------------------
        // DEMO A: Basic streaming
        //
        //         GetStreamingResponseAsync returns
        //         IAsyncEnumerable<ChatResponseUpdate>.
        //         Each update typically contains a small text fragment.
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Basic streaming — watch tokens arrive live");

        var prompt = "Write a short poem (4 lines) about the .NET ecosystem.";
        AppConfig.PrintInfo($"Prompt: {prompt}");
        Console.WriteLine();

        await foreach (ChatResponseUpdate update in
            chatClient.GetStreamingResponseAsync(prompt))
        {
            // Write each fragment without a newline so text flows naturally.
            // update.Text may be null for non-text chunks (e.g., role metadata).
            if (update.Text is not null)
                Console.Write(update.Text);
        }

        Console.WriteLine(); // newline after stream ends

        // -------------------------------------------------------
        // DEMO B: Capturing the full text while streaming
        //
        //         Often you need to display AND store the complete
        //         response (e.g., to add it back to chat history).
        //         Collect the text yourself while streaming.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Capture streamed text into a string");

        var systemMessage = new ChatMessage(ChatRole.System,
            "You are a concise technical writer.");
        var userMessage = new ChatMessage(ChatRole.User,
            "List 3 benefits of using dependency injection in .NET.");

        var fullText = new System.Text.StringBuilder();

        Console.Write("Streaming: ");
        await foreach (ChatResponseUpdate update in
            chatClient.GetStreamingResponseAsync([systemMessage, userMessage]))
        {
            if (update.Text is not null)
            {
                Console.Write(update.Text);   // stream to console
                fullText.Append(update.Text); // also capture
            }
        }
        Console.WriteLine();

        AppConfig.PrintInfo($"Captured {fullText.Length} characters.");

        // -------------------------------------------------------
        // DEMO C: Streaming with a CancellationToken
        //
        //         Always pass a CancellationToken in production so
        //         the request can be cancelled (e.g., user clicks
        //         "Stop", HTTP request is aborted, etc.).
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Streaming with CancellationToken (5-second timeout)");

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        Console.Write("Response (cancellable): ");
        try
        {
            await foreach (ChatResponseUpdate update in
                chatClient.GetStreamingResponseAsync(
                    "Briefly explain what async/await does in C#.",
                    cancellationToken: cts.Token))
            {
                if (update.Text is not null)
                    Console.Write(update.Text);
            }
            Console.WriteLine();
            AppConfig.PrintSuccess("Stream completed before cancellation.");
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine();
            AppConfig.PrintInfo("Stream was cancelled (timeout or user request).");
        }

        AppConfig.PrintSuccess("Example 02 complete!");
    }
}
