using System.ComponentModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase4_Middleware;

// ============================================================
// EXAMPLE 10 — Logging Middleware + Automatic Function Invocation
// ============================================================
// CONCEPT:
//   Microsoft.Extensions.AI uses a MIDDLEWARE PIPELINE model
//   borrowed from ASP.NET Core.  Instead of modifying your
//   IChatClient, you WRAP it with additional behaviour:
//
//     [Your code]
//         ↓
//     [LoggingChatClient]      — logs every request/response
//         ↓
//     [FunctionInvokingClient] — auto-calls tools
//         ↓
//     [OpenAIChatClient]       — actual API call
//
//   This is built using ChatClientBuilder.  Each "Use*()" call
//   wraps the chain with a new delegating client.
//
// KEY MIDDLEWARE COVERED HERE:
//   • UseLogging()            — logs prompts and responses via ILogger
//   • UseFunctionInvocation() — automatically executes tool calls
//                               (no manual tool-dispatch loop like Ex07)
//
// WHAT TO OBSERVE:
//   • Log output appears in the console alongside the response.
//   • Tool calls are handled silently — no manual dispatch needed.
//   • The same ILogger/logging infrastructure used everywhere in .NET.
// ============================================================

public static class Ex10_LoggingMiddleware
{
    // Simple tool for the automatic invocation demo.
    [Description("Gets the current weather for a city.")]
    private static string GetWeather(
        [Description("City name")] string city)
    {
        // Simulated data.
        var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["London"] = "12°C, partly cloudy",
            ["New York"] = "22°C, sunny",
            ["Tokyo"] = "28°C, humid",
            ["Kolkata"] = "35°C, hot and sunny",
            ["Berlin"] = "15°C, overcast"
        };
        return data.TryGetValue(city, out var weather)
            ? $"Weather in {city}: {weather}"
            : $"Weather data unavailable for {city}.";
    }

    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 10 — Logging Middleware + Automatic Function Invocation");

        // -------------------------------------------------------
        // STEP 1: Create an ILoggerFactory.
        //
        //         In a full app this is registered in DI.  Here we
        //         build one manually using AddConsole so log output
        //         goes to the console alongside our other output.
        // -------------------------------------------------------
        using ILoggerFactory loggerFactory = LoggerFactory.Create(builder =>
        {
            builder
                .SetMinimumLevel(LogLevel.Debug) // show all log levels
                .AddConsole(opts =>
                {
                    // Show timestamps in log output.
                    opts.TimestampFormat = "HH:mm:ss ";
                });
        });

        ILogger logger = loggerFactory.CreateLogger("Ex10_LoggingMiddleware");

        // -------------------------------------------------------
        // DEMO A: Logging middleware only
        //
        //         UseLogging() wraps the client with a
        //         LoggingChatClient that emits structured log events
        //         BEFORE (request) and AFTER (response) each call.
        //
        //         By default it does NOT log the message content
        //         (to avoid leaking PII).  You can enable that
        //         with EnableSensitiveData = true (dev only!).
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Logging middleware — observe log output");

        IChatClient loggingClient = new ChatClientBuilder(
                AppConfig.CreateOpenAIClient()
                    .GetChatClient(AppConfig.OpenAIChatModel)
                    .AsIChatClient())
            .UseLogging(loggerFactory)  // <-- wraps the client with logging
            .Build();

        logger.LogInformation("Sending a chat request (notice the MEAI log events below).");

        ChatResponse r1 = await loggingClient.GetResponseAsync(
            "What does 'middleware' mean in the context of ASP.NET Core?");

        AppConfig.PrintSection("Response");
        Console.WriteLine(r1.Text);

        // -------------------------------------------------------
        // DEMO B: UseFunctionInvocation — automatic tool execution
        //
        //         In Ex07 we wrote the manual dispatch loop.  With
        //         UseFunctionInvocation() the middleware handles it:
        //           1. Model returns a FunctionCallContent.
        //           2. The middleware executes the tool.
        //           3. The result is added to history automatically.
        //           4. Another model call is made with the result.
        //           5. Final answer is returned to you.
        //
        //         You don't write ANY tool-dispatch code!
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Automatic function invocation — no manual dispatch loop");

        IChatClient autoFunctionClient = new ChatClientBuilder(
                AppConfig.CreateOpenAIClient()
                    .GetChatClient(AppConfig.OpenAIChatModel)
                    .AsIChatClient())
            .UseLogging(loggerFactory)         // log all steps
            .UseFunctionInvocation()           // auto-execute tool calls
            .Build();

        var tools = new List<AITool>
        {
            AIFunctionFactory.Create(GetWeather)
        };

        var options = new ChatOptions { Tools = tools };

        AppConfig.PrintInfo("Ask includes two cities — watch automatic tool calls in the logs.");

        ChatResponse autoResponse = await autoFunctionClient.GetResponseAsync(
            "What's the weather like in London and Tokyo right now?",
            options);

        AppConfig.PrintSection("Final Answer");
        Console.WriteLine(autoResponse.Text);

        // -------------------------------------------------------
        // DEMO C: Logging with sensitive data enabled (DEV ONLY)
        //
        //         EnableSensitiveData = true makes the logging
        //         middleware include the full message text in logs.
        //         NEVER enable this in production — it logs all
        //         user prompts and model responses.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Sensitive data via OpenTelemetry (dev only)");

        // NOTE: EnableSensitiveData is a property of OpenTelemetryChatClient,
        // not LoggingChatClient. Use UseOpenTelemetry to include full message text in spans.
        IChatClient verboseClient = new ChatClientBuilder(
                AppConfig.CreateOpenAIClient()
                    .GetChatClient(AppConfig.OpenAIChatModel)
                    .AsIChatClient())
            .UseLogging(loggerFactory)
            .UseOpenTelemetry(loggerFactory, configure: opts =>
            {
                // Includes full prompt/response text in OTEL span attributes.
                // NEVER enable this in production — it logs all user prompts!
                opts.EnableSensitiveData = true;
            })
            .Build();

        logger.LogInformation("Sensitive data OTEL is ENABLED for this client.");

        ChatResponse r3 = await verboseClient.GetResponseAsync("Say 'Hello from MEAI!'");
        AppConfig.PrintInfo($"Response: {r3.Text}");

        // The OTEL traces above will include the full prompt and response text.

        AppConfig.PrintSuccess("Example 10 complete!");
    }
}
