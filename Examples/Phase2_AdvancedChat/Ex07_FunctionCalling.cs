using System.ComponentModel;
using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase2_AdvancedChat;

// ============================================================
// EXAMPLE 07 — Function Calling (Tool Use)
// ============================================================
// CONCEPT:
//   Function calling (also called "tool use") lets the model
//   invoke real code in your application.  The workflow is:
//
//     1. You describe your tools to the model (AIFunction objects).
//     2. You send a user message + the tool list.
//     3. The model decides IF and WHICH tool to call, and with
//        WHAT arguments — all based on natural language.
//     4. The model returns a FunctionCallContent in its response.
//     5. Your code executes the tool and returns the result.
//     6. You send the result back and the model gives a final answer.
//
//   With UseFunctionInvocation() middleware (step 5+6 are automatic).
//   See Ex08 in the Middleware section for the fully automatic version.
//
// KEY TYPES:
//   • AIFunction              — describes a callable tool
//   • AIFunctionFactory       — creates AIFunctions from C# methods
//   • FunctionCallContent     — model's request to call a tool
//   • FunctionResultContent   — your tool's response
//   • ChatOptions.Tools       — list of tools available to the model
//
// WHAT TO OBSERVE:
//   • The model intelligently selects the right tool and arguments.
//   • You control exactly what data the model can access.
//   • Tools make the model grounded in real data (e.g., current time).
// ============================================================

public static class Ex07_FunctionCalling
{
    // -------------------------------------------------------
    // Tool implementations — plain C# methods.
    //
    // The [Description] attribute on the METHOD explains its
    // purpose to the model (included in the tool schema).
    // The [Description] on PARAMETERS tells the model what
    // each argument means.  Good descriptions = better accuracy.
    // -------------------------------------------------------

    [Description("Gets the current date and time in the specified timezone.")]
    private static string GetCurrentDateTime(
        [Description("IANA timezone name, e.g. 'UTC', 'America/New_York'")] string timezone = "UTC")
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(timezone);
            var localTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
            return $"Current date/time in {timezone}: {localTime:yyyy-MM-dd HH:mm:ss}";
        }
        catch
        {
            return $"Current UTC date/time: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}";
        }
    }

    [Description("Converts an amount from one currency to another using current rates.")]
    private static string ConvertCurrency(
        [Description("Amount to convert")] decimal amount,
        [Description("Source currency code, e.g. 'USD'")] string fromCurrency,
        [Description("Target currency code, e.g. 'EUR'")] string toCurrency)
    {
        // Simulated exchange rates (in a real app, call a FX API).
        var rates = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["USD"] = 1.00m, ["EUR"] = 0.92m, ["GBP"] = 0.79m,
            ["JPY"] = 149.5m, ["CAD"] = 1.36m, ["AUD"] = 1.53m, ["PKR"] = 278.5m
        };

        if (!rates.TryGetValue(fromCurrency, out var fromRate) ||
            !rates.TryGetValue(toCurrency, out var toRate))
            return $"Unknown currency. Supported: {string.Join(", ", rates.Keys)}";

        decimal result = amount / fromRate * toRate;
        return $"{amount} {fromCurrency.ToUpper()} = {result:F2} {toCurrency.ToUpper()} (simulated rates)";
    }

    [Description("Looks up technical documentation for a .NET type or namespace.")]
    private static string GetDotNetDocs(
        [Description("The .NET type or namespace to look up, e.g. 'HttpClient', 'System.Linq'")] string typeName)
    {
        // Simulated doc lookup (in a real app, query a vector store or docs API).
        var docs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["HttpClient"] = "HttpClient: Provides a class for sending HTTP requests and receiving responses. Thread-safe, reuse instances. Namespace: System.Net.Http",
            ["List<T>"] = "List<T>: Generic dynamic array. O(1) add, O(n) insert/remove. Namespace: System.Collections.Generic",
            ["Task"] = "Task: Represents an async operation. Use with async/await. Namespace: System.Threading.Tasks",
            ["IChatClient"] = "IChatClient: MEAI abstraction for chat AI services. Supports GetResponseAsync and GetStreamingResponseAsync. Namespace: Microsoft.Extensions.AI"
        };

        return docs.TryGetValue(typeName, out var doc)
            ? doc
            : $"No documentation found for '{typeName}'. Try searching docs.microsoft.com.";
    }

    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 07 — Function Calling (Tool Use)");

        // -------------------------------------------------------
        // STEP 1: Wrap C# methods as AIFunction objects.
        //
        //         AIFunctionFactory.Create() inspects the method's
        //         signature and [Description] attributes to build
        //         a tool schema that is sent to the model.
        // -------------------------------------------------------
        var tools = new List<AITool>
        {
            AIFunctionFactory.Create(GetCurrentDateTime),
            AIFunctionFactory.Create(ConvertCurrency),
            AIFunctionFactory.Create(GetDotNetDocs)
        };

        AppConfig.PrintInfo("Registered tools:");
        foreach (var tool in tools)
            AppConfig.PrintInfo($"  • {tool.Name}: {tool.Description}");

        // Register tools with the client options.
        var options = new ChatOptions { Tools = tools };

        IChatClient chatClient = AppConfig.CreateOpenAIClient()
            .GetChatClient(AppConfig.OpenAIChatModel)
            .AsIChatClient();

        // -------------------------------------------------------
        // DEMO A: Manual tool execution loop
        //
        //         This is the raw, step-by-step version so you
        //         understand what is happening under the hood.
        //         The middleware version (UseFunctionInvocation) in
        //         Ex10 handles this loop for you automatically.
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Manual tool execution — step by step");

        var history = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System, "You are a helpful assistant with access to tools. Use them to answer factually."),
            new ChatMessage(ChatRole.User, "What time is it in Tokyo, and how much is 100 USD in JPY?")
        };

        bool keepLooping = true;
        while (keepLooping)
        {
            ChatResponse response = await chatClient.GetResponseAsync(history, options);

            // Add the model's response to history (important: includes tool call metadata).
            // response.Messages contains the assistant message(s) — add them all.
            foreach (var msg in response.Messages) history.Add(msg);

            keepLooping = false; // assume done unless we find tool calls

            // Check each content item in the last assistant message.
            foreach (var content in response.Messages[^1].Contents)
            {
                if (content is FunctionCallContent toolCall)
                {
                    keepLooping = true; // model wants more tool calls

                    AppConfig.PrintInfo($"Model calling tool: {toolCall.Name}({string.Join(", ", toolCall.Arguments?.Select(a => $"{a.Key}={a.Value}") ?? [])})");

                    // Execute the tool — dispatch based on name.
                    string toolResult = toolCall.Name switch
                    {
                        nameof(GetCurrentDateTime) =>
                            GetCurrentDateTime(toolCall.Arguments?["timezone"]?.ToString() ?? "UTC"),

                        nameof(ConvertCurrency) =>
                            ConvertCurrency(
                                decimal.Parse(toolCall.Arguments?["amount"]?.ToString() ?? "0"),
                                toolCall.Arguments?["fromCurrency"]?.ToString() ?? "USD",
                                toolCall.Arguments?["toCurrency"]?.ToString() ?? "USD"),

                        nameof(GetDotNetDocs) =>
                            GetDotNetDocs(toolCall.Arguments?["typeName"]?.ToString() ?? ""),

                        _ => "Tool not found."
                    };

                    AppConfig.PrintInfo($"Tool result: {toolResult}");

                    // Add the tool result back to history as a tool message.
                    history.Add(new ChatMessage(ChatRole.Tool,
                    [
                        new FunctionResultContent(toolCall.CallId, toolResult)
                    ]));
                }
            }

            if (!keepLooping)
            {
                // No more tool calls — print final answer.
                AppConfig.PrintSection("Final answer from model");
                Console.WriteLine(response.Text);
            }
        }

        // -------------------------------------------------------
        // DEMO B: Multiple tool calls in a single turn
        //
        //         Models can request multiple tools simultaneously.
        //         The loop above handles this naturally.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Multiple tools — docs lookup + time");

        var multiHistory = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System, "Use available tools to answer precisely."),
            new ChatMessage(ChatRole.User,
                "What is HttpClient in .NET? Also, what is the current UTC time?")
        };

        bool loop2 = true;
        while (loop2)
        {
            ChatResponse r2 = await chatClient.GetResponseAsync(multiHistory, options);
            foreach (var msg in r2.Messages) multiHistory.Add(msg);
            loop2 = false;

            foreach (var c in r2.Messages[^1].Contents)
            {
                if (c is FunctionCallContent tc)
                {
                    loop2 = true;
                    string result = tc.Name switch
                    {
                        nameof(GetCurrentDateTime) =>
                            GetCurrentDateTime(tc.Arguments?["timezone"]?.ToString() ?? "UTC"),
                        nameof(GetDotNetDocs) =>
                            GetDotNetDocs(tc.Arguments?["typeName"]?.ToString() ?? ""),
                        nameof(ConvertCurrency) =>
                            ConvertCurrency(
                                decimal.Parse(tc.Arguments?["amount"]?.ToString() ?? "0"),
                                tc.Arguments?["fromCurrency"]?.ToString() ?? "USD",
                                tc.Arguments?["toCurrency"]?.ToString() ?? "USD"),
                        _ => "Unknown tool."
                    };

                    AppConfig.PrintInfo($"Tool [{tc.Name}] → {result}");
                    multiHistory.Add(new ChatMessage(ChatRole.Tool,
                        [new FunctionResultContent(tc.CallId, result)]));
                }
            }

            if (!loop2)
                Console.WriteLine(r2.Text);
        }

        AppConfig.PrintSuccess("Example 07 complete!");
        AppConfig.PrintInfo("Tip: See Ex10_LoggingMiddleware for automatic tool invocation via UseFunctionInvocation().");
    }
}
