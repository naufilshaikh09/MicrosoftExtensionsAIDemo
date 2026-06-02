using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase1_Foundation;

// ============================================================
// EXAMPLE 03 — Multi-Turn Conversations
// ============================================================
// CONCEPT:
//   LLMs are stateless — they don't remember previous messages.
//   To have a real conversation you must send the FULL history
//   with every request.  This is the foundational pattern behind
//   every chat application (ChatGPT, Copilot, etc.).
//
// KEY TYPES USED:
//   • List<ChatMessage>  — the conversation history buffer
//   • ChatRole.Assistant — used when adding the model's reply back
//
// WHAT TO OBSERVE:
//   • Each request includes all prior messages.
//   • The model's reply is appended to the list before the next call.
//   • Without this pattern, the model would have no context.
// ============================================================

public static class Ex03_MultiTurnChat
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 03 — Multi-Turn Conversations");

        IChatClient chatClient = AppConfig.CreateOpenAIClient()
            .GetChatClient(AppConfig.OpenAIChatModel)
            .AsIChatClient();

        // -------------------------------------------------------
        // DEMO A: Automated multi-turn exchange
        //
        //         The conversation history list is the memory of
        //         the chat session.  We start with a system prompt
        //         that gives the assistant a persona, then add
        //         user turns and assistant replies as the exchange
        //         progresses.
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Automated multi-turn conversation");

        // Start with a system message that sets the context.
        var history = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System,
                "You are a friendly .NET tutor. Answer concisely in 2-3 sentences.")
        };

        // Simulate a realistic learning conversation.
        string[] userTurns =
        [
            "What is the difference between IEnumerable and IQueryable?",
            "Can you give me a one-line code example of each?",
            "Which one should I use with Entity Framework Core?"
        ];

        foreach (string userInput in userTurns)
        {
            // Add the user's message to history.
            history.Add(new ChatMessage(ChatRole.User, userInput));

            Console.ForegroundColor = ConsoleColor.White;
            Console.WriteLine($"\n[User]      : {userInput}");
            Console.ResetColor();

            // Send the FULL history to the model.
            // The model sees ALL prior messages so it can reference
            // earlier answers (e.g., "the example I just gave").
            ChatResponse response = await chatClient.GetResponseAsync(history);

            string assistantReply = response.Text ?? string.Empty;
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"[Assistant] : {assistantReply}");
            Console.ResetColor();

            // CRITICAL: Append the assistant's reply to history.
            // If you skip this step the model loses track of what it said.
            history.Add(new ChatMessage(ChatRole.Assistant, assistantReply));
        }

        AppConfig.PrintInfo($"\nTotal messages in history: {history.Count}");
        AppConfig.PrintInfo("(1 system + 3 user + 3 assistant = 7 total)");

        // -------------------------------------------------------
        // DEMO B: Interactive REPL (Read-Eval-Print Loop)
        //
        //         This is the pattern used in real chat UIs.
        //         Type your messages in the console; the model
        //         remembers everything said in the session.
        //         Type 'exit' or 'quit' to end the conversation.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Interactive REPL — type your own messages");
        Console.WriteLine("  (type 'exit' to end, 'history' to see message count)\n");

        var replHistory = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System,
                "You are a helpful assistant. Be concise.")
        };

        while (true)
        {
            Console.ForegroundColor = ConsoleColor.White;
            Console.Write("You: ");
            Console.ResetColor();

            string? input = Console.ReadLine()?.Trim();

            if (string.IsNullOrWhiteSpace(input)) continue;
            if (input.Equals("exit", StringComparison.OrdinalIgnoreCase) ||
                input.Equals("quit", StringComparison.OrdinalIgnoreCase)) break;

            if (input.Equals("history", StringComparison.OrdinalIgnoreCase))
            {
                AppConfig.PrintInfo($"History has {replHistory.Count} messages.");
                continue;
            }

            replHistory.Add(new ChatMessage(ChatRole.User, input));

            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("AI: ");
            Console.ResetColor();

            // Stream the response for a more natural feel.
            var replyBuilder = new System.Text.StringBuilder();
            await foreach (ChatResponseUpdate update in
                chatClient.GetStreamingResponseAsync(replHistory))
            {
                if (update.Text is not null)
                {
                    Console.Write(update.Text);
                    replyBuilder.Append(update.Text);
                }
            }
            Console.WriteLine();

            replHistory.Add(new ChatMessage(ChatRole.Assistant, replyBuilder.ToString()));
        }

        AppConfig.PrintSuccess("Example 03 complete!");
    }
}
