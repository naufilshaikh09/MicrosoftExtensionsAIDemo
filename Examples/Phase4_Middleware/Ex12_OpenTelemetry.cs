using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using MicrosoftExtensionsAIDemo.Config;
using OpenTelemetry;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;

namespace MicrosoftExtensionsAIDemo.Examples.Phase4_Middleware;

// ============================================================
// EXAMPLE 12 — OpenTelemetry (Observability)
// ============================================================
// CONCEPT:
//   In production you MUST be able to answer:
//     • How many AI calls are we making per minute?
//     • What is the average latency of model requests?
//     • How many tokens are we consuming?
//     • Which requests failed, and why?
//
//   OpenTelemetry (OTEL) is the vendor-neutral observability
//   standard.  MEAI's UseOpenTelemetry() middleware emits:
//
//   TRACES:
//     • gen_ai.client.operation  — one span per chat/embedding call
//       Attributes: gen_ai.system, gen_ai.model, gen_ai.operation.name,
//                   gen_ai.request.temperature, gen_ai.response.finish_reasons
//
//   METRICS:
//     • gen_ai.client.token.usage      — histogram of token counts
//     • gen_ai.client.operation.duration — histogram of latency
//
//   These are exported to whatever backend you configure:
//   Jaeger, Zipkin, Azure Monitor / App Insights, Grafana, etc.
//   Here we use the ConsoleExporter so you can see raw OTEL data.
//
// WHAT TO OBSERVE:
//   • Trace spans appear in the console after each request.
//   • Token usage and latency are captured automatically.
//   • No application code changes needed — middleware handles it.
// ============================================================

public static class Ex12_OpenTelemetry
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 12 — OpenTelemetry (Observability)");

        // -------------------------------------------------------
        // STEP 1: Configure the OpenTelemetry SDK.
        //
        //         In ASP.NET Core apps this is done via
        //         builder.Services.AddOpenTelemetry().
        //         Here we configure it manually.
        //
        //         IMPORTANT sources to subscribe to:
        //           "Microsoft.Extensions.AI" — MEAI traces
        //
        //         The ConsoleExporter prints spans to stdout.
        //         Replace with OtlpExporter to send to Jaeger/OTLP.
        // -------------------------------------------------------
        using TracerProvider tracerProvider = Sdk.CreateTracerProviderBuilder()
            .AddSource("Microsoft.Extensions.AI")   // subscribe to MEAI's activity source
            .AddConsoleExporter()                    // print spans to console
            .Build();

        using MeterProvider meterProvider = Sdk.CreateMeterProviderBuilder()
            .AddMeter("Microsoft.Extensions.AI")    // subscribe to MEAI metrics
            .AddConsoleExporter()                   // print metrics to console
            .Build();

        // -------------------------------------------------------
        // STEP 2: Add the logging factory (so MEAI logs correlate
        //         with traces via trace IDs).
        // -------------------------------------------------------
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b =>
            b.SetMinimumLevel(LogLevel.Information).AddConsole());

        // -------------------------------------------------------
        // STEP 3: Build the OTEL-instrumented client.
        //
        //         UseOpenTelemetry() wraps the client with an
        //         OpenTelemetryChatClient that creates spans and
        //         records metrics for every request.
        //
        //         EnableSensitiveData = true would include message
        //         content in span attributes — disable in production.
        // -------------------------------------------------------
        IChatClient otelClient = new ChatClientBuilder(
                AppConfig.CreateOpenAIClient()
                    .GetChatClient(AppConfig.OpenAIChatModel)
                    .AsIChatClient())
            .UseLogging(loggerFactory)
            .UseOpenTelemetry(
                loggerFactory: loggerFactory,
                configure: opts =>
                {
                    // NEVER set this true in production — logs all prompts!
                    opts.EnableSensitiveData = false;
                })
            .Build();

        // -------------------------------------------------------
        // DEMO A: Single request — watch the span output
        //
        //         After the request you will see a console trace
        //         block containing:
        //           Activity.DisplayName   = "chat gpt-4o-mini"
        //           Activity.Duration      = <latency>
        //           gen_ai.response.model  = "gpt-4o-mini"
        //           gen_ai.usage.input_tokens / output_tokens
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Single request — observe OTEL span in console");
        AppConfig.PrintInfo("(OTEL trace will appear below after the response)");
        Console.WriteLine();

        ChatResponse r1 = await otelClient.GetResponseAsync(
            "In one sentence: what is OpenTelemetry?");

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"\nModel: {r1.Text}");
        Console.ResetColor();

        // -------------------------------------------------------
        // DEMO B: Multiple requests — metrics accumulate
        //
        //         gen_ai.client.token.usage histogram and
        //         gen_ai.client.operation.duration histogram
        //         are updated for each request.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Multiple requests — metrics accumulate");

        string[] prompts =
        [
            "What is a microservice?",
            "What is event sourcing?",
            "What is CQRS?"
        ];

        foreach (string prompt in prompts)
        {
            AppConfig.PrintInfo($"Request: {prompt}");
            ChatResponse r = await otelClient.GetResponseAsync(prompt);
            AppConfig.PrintInfo($"Answer : {r.Text?[..Math.Min(80, r.Text?.Length ?? 0)]}...");
            Console.WriteLine();
        }

        // -------------------------------------------------------
        // DEMO C: Streaming with OTEL
        //
        //         UseOpenTelemetry also instruments streaming calls.
        //         The span duration covers the full stream lifetime.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Streaming + OTEL");

        AppConfig.PrintInfo("Streaming response (span recorded after stream ends):");
        Console.Write("Response: ");
        await foreach (var update in otelClient.GetStreamingResponseAsync(
            "List 3 benefits of distributed tracing."))
        {
            if (update.Text is not null) Console.Write(update.Text);
        }
        Console.WriteLine();

        // -------------------------------------------------------
        // DEMO D: What OTEL enables in production
        // -------------------------------------------------------
        AppConfig.PrintSection("D) Production patterns (reference)");

        Console.WriteLine("""
              Production setup (ASP.NET Core):
              
              builder.Services.AddOpenTelemetry()
                  .WithTracing(t => t
                      .AddSource("Microsoft.Extensions.AI")
                      .AddAzureMonitorTraceExporter())   // Azure App Insights
                  .WithMetrics(m => m
                      .AddMeter("Microsoft.Extensions.AI")
                      .AddAzureMonitorMetricExporter());
              
              This sends:
                • AI call traces  → Application Insights / Jaeger / Zipkin
                • Token metrics   → Grafana / Azure Monitor dashboards
                • Errors          → Alerts / SLO monitoring
          """);

        AppConfig.PrintSuccess("Example 12 complete!");
    }
}
