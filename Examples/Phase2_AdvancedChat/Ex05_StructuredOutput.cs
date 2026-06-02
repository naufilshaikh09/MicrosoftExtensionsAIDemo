using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase2_AdvancedChat;

// ============================================================
// EXAMPLE 05 — Structured Output
// ============================================================
// CONCEPT:
//   Normally the model returns plain text. Structured output
//   instructs the model to return JSON that matches a C# type.
//   Microsoft.Extensions.AI handles:
//     1. Generating the JSON schema from your C# class
//     2. Sending the schema to the model as a format constraint
//     3. Deserialising the JSON response back to your C# object
//
//   This means NO manual JSON.Parse, NO regex, NO fragile string
//   parsing — just strongly typed C# objects right out of the box.
//
// KEY METHOD:
//   chatClient.GetResponseAsync<T>(messages) — typed overload
//
// WHAT TO OBSERVE:
//   • The returned object is fully typed and immediately usable.
//   • The model is constrained to the schema, reducing hallucinations.
//   • Nested types and collections are supported.
// ============================================================

public static class Ex05_StructuredOutput
{
    // -------------------------------------------------------
    // Domain models that the AI will populate.
    //
    // Best practices:
    //   • Keep names self-descriptive (the model sees them as schema).
    //   • Use nullable for optional fields.
    //   • Add [JsonPropertyName] for stable serialisation.
    // -------------------------------------------------------

    public record BookRecommendation(
        [property: JsonPropertyName("title")]       string Title,
        [property: JsonPropertyName("author")]      string Author,
        [property: JsonPropertyName("year")]        int Year,
        [property: JsonPropertyName("reason")]      string Reason,
        [property: JsonPropertyName("difficulty")]  string Difficulty   // "Beginner" | "Intermediate" | "Advanced"
    );

    public record BookList(
        [property: JsonPropertyName("topic")]       string Topic,
        [property: JsonPropertyName("books")]       List<BookRecommendation> Books
    );

    public record CodeReview(
        [property: JsonPropertyName("issues")]          List<CodeIssue> Issues,
        [property: JsonPropertyName("overall_score")]   int OverallScore,  // 1-10
        [property: JsonPropertyName("summary")]         string Summary
    );

    public record CodeIssue(
        [property: JsonPropertyName("severity")]    string Severity,   // "low" | "medium" | "high"
        [property: JsonPropertyName("line_hint")]   string LineHint,
        [property: JsonPropertyName("description")] string Description,
        [property: JsonPropertyName("suggestion")]  string Suggestion
    );

    public record SentimentAnalysis(
        [property: JsonPropertyName("sentiment")]   string Sentiment,  // "positive" | "negative" | "neutral"
        [property: JsonPropertyName("confidence")]  double Confidence, // 0.0 – 1.0
        [property: JsonPropertyName("keywords")]    List<string> Keywords,
        [property: JsonPropertyName("explanation")] string Explanation
    );

    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 05 — Structured Output");

        IChatClient chatClient = AppConfig.CreateOpenAIClient()
            .GetChatClient(AppConfig.OpenAIChatModel)
            .AsIChatClient();

        // -------------------------------------------------------
        // DEMO A: Book recommendations as a typed list
        //
        //         GetResponseAsync<T>() does three things:
        //           1. Serialises the JSON schema of T into the prompt
        //           2. Calls the model with a format constraint
        //           3. Deserialises the response JSON into T
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Book list (nested types + collections)");

        var messages = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System,
                "You are a helpful book recommender. Always respond with exactly 3 books."),
            new ChatMessage(ChatRole.User,
                "Recommend 3 books for learning C# for a beginner coming from Python.")
        };

        // The generic type parameter drives the schema and deserialisation.
        BookList? bookList = (await chatClient.GetResponseAsync<BookList>(messages)).Result;

        if (bookList is not null)
        {
            AppConfig.PrintInfo($"Topic: {bookList.Topic}");
            foreach (var book in bookList.Books)
            {
                Console.WriteLine(
                    $"  • [{book.Difficulty}] {book.Title} by {book.Author} ({book.Year})");
                Console.WriteLine($"    → {book.Reason}");
            }
        }

        // -------------------------------------------------------
        // DEMO B: Code review — structured analysis of code
        //
        //         This pattern is common in AI-powered dev tools.
        //         By asking the model for structured output you get
        //         machine-readable results you can act on in code.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Code review — structured analysis");

        string codeToReview = """
            public string GetUser(int id) {
                var conn = new SqlConnection("Server=prod;Password=admin123");
                conn.Open();
                var cmd = new SqlCommand("SELECT * FROM users WHERE id = " + id, conn);
                return cmd.ExecuteScalar().ToString();
            }
            """;

        var reviewMessages = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System,
                "You are a senior .NET code reviewer. Identify security and quality issues."),
            new ChatMessage(ChatRole.User,
                $"Review this C# code:\n```csharp\n{codeToReview}\n```")
        };

        CodeReview? review = (await chatClient.GetResponseAsync<CodeReview>(reviewMessages)).Result;

        if (review is not null)
        {
            AppConfig.PrintInfo($"Overall score: {review.OverallScore}/10");
            AppConfig.PrintInfo($"Summary: {review.Summary}");
            foreach (var issue in review.Issues)
            {
                Console.ForegroundColor = issue.Severity == "high"
                    ? ConsoleColor.Red
                    : issue.Severity == "medium" ? ConsoleColor.Yellow : ConsoleColor.White;
                Console.WriteLine($"  [{issue.Severity.ToUpper()}] {issue.LineHint}");
                Console.WriteLine($"    Problem: {issue.Description}");
                Console.WriteLine($"    Fix    : {issue.Suggestion}");
                Console.ResetColor();
            }
        }

        // -------------------------------------------------------
        // DEMO C: Sentiment analysis — a common NLP task
        //
        //         Instead of calling a separate NLP service, you can
        //         ask the LLM to analyse text and return structured
        //         sentiment data.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Sentiment analysis");

        string[] reviews =
        [
            "This library is absolutely fantastic! Saved me hours of work.",
            "Terrible documentation. I couldn't get it to run at all.",
            "It's okay, does what it says but nothing impressive."
        ];

        foreach (string reviewText in reviews)
        {
            SentimentAnalysis? sentiment = (await chatClient.GetResponseAsync<SentimentAnalysis>(
                $"Analyse the sentiment of this text: \"{reviewText}\"")).Result;

            if (sentiment is not null)
            {
                var colour = sentiment.Sentiment switch
                {
                    "positive" => ConsoleColor.Green,
                    "negative" => ConsoleColor.Red,
                    _ => ConsoleColor.Yellow
                };
                Console.ForegroundColor = colour;
                Console.WriteLine(
                    $"  {sentiment.Sentiment.ToUpper()} ({sentiment.Confidence:P0}) — {reviewText[..Math.Min(40, reviewText.Length)]}...");
                Console.ResetColor();
                AppConfig.PrintInfo($"  Keywords: {string.Join(", ", sentiment.Keywords)}");
            }
        }

        AppConfig.PrintSuccess("Example 05 complete!");
    }
}
