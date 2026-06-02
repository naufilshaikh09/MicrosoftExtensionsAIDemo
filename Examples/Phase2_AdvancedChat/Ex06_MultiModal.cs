using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase2_AdvancedChat;

// ============================================================
// EXAMPLE 06 — Multi-Modal: Images and Rich Content
// ============================================================
// CONCEPT:
//   Modern models (gpt-4o, llama3.2-vision, etc.) can process
//   more than text.  Microsoft.Extensions.AI represents all content
//   types through a hierarchy rooted in AIContent:
//
//   AIContent
//   ├── TextContent           — plain text
//   ├── DataContent           — raw bytes with a media type (image, audio…)
//   ├── UriContent            — a URL pointing to online content
//   ├── ImageContent          — convenience wrapper for images
//   └── FunctionCallContent   — tool invocation (see Ex07)
//
//   A single ChatMessage can contain a MIX of content types.
//   For example: a question (TextContent) + an image (DataContent).
//
// WHAT TO OBSERVE:
//   • DataContent takes raw bytes + a MIME type.
//   • UriContent references an online image by URL.
//   • You can mix TextContent and image content in one message.
//
// NOTE:
//   This example uses a sample image URL from the internet.
//   To use a local file, read it with File.ReadAllBytes() and
//   pass it to DataContent with the "image/jpeg" media type.
// ============================================================

public static class Ex06_MultiModal
{
    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 06 — Multi-Modal: Images and Rich Content");

        // Use gpt-4o which supports vision.
        // If you configured a different model that does not support
        // vision, this example will throw an API error.
        IChatClient chatClient = AppConfig.CreateOpenAIClient()
            .GetChatClient("gpt-4o")      // vision-capable model
            .AsIChatClient();

        // -------------------------------------------------------
        // DEMO A: Image via URL (UriContent)
        //
        //         The simplest way — point to a public image URL.
        //         The model fetches and analyses the image.
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Analyse an image by URL");

        // A public sample image (NASA Hubble photo).
        var imageUrl = new Uri("https://upload.wikimedia.org/wikipedia/commons/thumb/4/47/PNG_transparency_demonstration_1.png/280px-PNG_transparency_demonstration_1.png");

        var urlMessages = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System,
                "You are a helpful image analyst. Describe images concisely."),
            new ChatMessage(ChatRole.User,
            [
                // Mix TextContent and UriContent in the same message.
                new TextContent("Describe this image and list 3 things you see in it."),
                new UriContent(imageUrl, "image/png")   // media type tells the model what to expect
            ])
        };

        ChatResponse urlResponse = await chatClient.GetResponseAsync(urlMessages);
        Console.WriteLine(urlResponse.Text);

        // -------------------------------------------------------
        // DEMO B: Image via bytes (DataContent)
        //
        //         Use this when you have the raw bytes — e.g., an
        //         image uploaded by a user, captured from a camera,
        //         or read from a local file.
        //
        //         DataContent(byte[] data, string mediaType)
        //           - data      : the raw image bytes
        //           - mediaType : MIME type ("image/jpeg", "image/png", etc.)
        //
        //         The bytes are base64-encoded internally and embedded
        //         in the API request.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Analyse an image from bytes (DataContent)");

        // Download the image bytes to simulate "reading a local file".
        byte[] imageBytes;
        using (var httpClient = new HttpClient())
        {
            imageBytes = await httpClient.GetByteArrayAsync(imageUrl);
        }

        AppConfig.PrintInfo($"Image size: {imageBytes.Length:N0} bytes");

        var bytesMessages = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.User,
            [
                new TextContent("What colours dominate this image?"),
                // DataContent embeds the raw bytes — good for local files.
                new DataContent(imageBytes, "image/png")
            ])
        };

        ChatResponse bytesResponse = await chatClient.GetResponseAsync(bytesMessages);
        Console.WriteLine(bytesResponse.Text);

        // -------------------------------------------------------
        // DEMO C: Structured output from an image
        //
        //         Combine multi-modal input with typed output (Ex05).
        //         Here we ask the model to return an image analysis
        //         as a structured C# object.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Structured output from an image");

        var analysisMessages = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System,
                "You are an image tagger."),
            new ChatMessage(ChatRole.User,
            [
                new TextContent("Analyse this image and provide structured results."),
                new UriContent(imageUrl, "image/png")
            ])
        };

        ImageAnalysis? analysis = (await chatClient.GetResponseAsync<ImageAnalysis>(analysisMessages)).Result;

        if (analysis is not null)
        {
            AppConfig.PrintInfo($"Description : {analysis.Description}");
            AppConfig.PrintInfo($"Tags        : {string.Join(", ", analysis.Tags)}");
            AppConfig.PrintInfo($"Dominant    : {string.Join(", ", analysis.DominantColors)}");
        }

        // -------------------------------------------------------
        // DEMO D: Reading a local file
        //         (commented out — replace path with a real image)
        // -------------------------------------------------------
        AppConfig.PrintSection("D) Local file pattern (code reference)");

        AppConfig.PrintInfo("To analyse a local image file, use:");
        Console.WriteLine("""
              byte[] localBytes = File.ReadAllBytes("photo.jpg");
              var msg = new ChatMessage(ChatRole.User,
              [
                  new TextContent("Describe this image."),
                  new DataContent(localBytes, "image/jpeg")   // or "image/png"
              ]);
              var response = await chatClient.GetResponseAsync([msg]);
          """);

        AppConfig.PrintSuccess("Example 06 complete!");
    }

    // Structured model for image analysis results.
    private record ImageAnalysis(
        string Description,
        List<string> Tags,
        List<string> DominantColors
    );
}
