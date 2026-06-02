using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase3_Embeddings;

// ============================================================
// EXAMPLE 08 — Basic Embeddings with IEmbeddingGenerator
// ============================================================
// CONCEPT:
//   An embedding is a list of floating-point numbers (a vector)
//   that represents the semantic meaning of a piece of text.
//   Texts with SIMILAR meanings produce SIMILAR vectors (they
//   are "close" in vector space).  This is the foundation of:
//     • Semantic search        (find docs by meaning, not keywords)
//     • Clustering             (group similar documents)
//     • Recommendations        (find similar items)
//     • Retrieval-Augmented Generation (RAG)
//
//   IEmbeddingGenerator<TInput, TEmbedding> is the MEAI abstraction
//   for embedding generation, equivalent to IChatClient for chat.
//
// KEY TYPES:
//   • IEmbeddingGenerator<string, Embedding<float>>  — the interface
//   • Embedding<float>         — wraps the float[] vector
//   • GeneratedEmbeddings<T>   — list of embeddings + usage
//
// WHAT TO OBSERVE:
//   • A vector for "dog" is close to "puppy" but far from "database".
//   • Cosine similarity measures how "close" two vectors are (0 to 1).
//   • The vector dimension depends on the model (e.g., 1536 for ada-002).
// ============================================================

public static class Ex08_BasicEmbeddings
{
    /// <summary>
    /// Computes cosine similarity between two float vectors.
    /// Result ranges from -1 (opposite) to +1 (identical).
    /// For semantic similarity, values near 1.0 mean very similar.
    /// </summary>
    private static float CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        // Cosine similarity = (A · B) / (|A| × |B|)
        // where · is dot product and |v| is the vector magnitude.
        float dot = 0f, magA = 0f, magB = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            dot  += a[i] * b[i];
            magA += a[i] * a[i];
            magB += b[i] * b[i];
        }
        return dot / (MathF.Sqrt(magA) * MathF.Sqrt(magB));
    }

    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 08 — Basic Embeddings with IEmbeddingGenerator");

        // -------------------------------------------------------
        // STEP 1: Create IEmbeddingGenerator.
        //
        //         Just like IChatClient, you wrap the provider's
        //         client with .AsIEmbeddingGenerator() to get the
        //         provider-agnostic interface.
        //
        //         The two type parameters are:
        //           TInput   = string  (text input)
        //           TEmbedding = Embedding<float> (float vector output)
        // -------------------------------------------------------
        IEmbeddingGenerator<string, Embedding<float>> generator =
            AppConfig.CreateOpenAIClient()
                .GetEmbeddingClient(AppConfig.OpenAIEmbeddingModel)
                .AsIEmbeddingGenerator();

        AppConfig.PrintInfo($"Embedding model: {AppConfig.OpenAIEmbeddingModel}");

        // -------------------------------------------------------
        // DEMO A: Generate a single embedding
        //
        //         GenerateAsync(string) returns one vector.
        //         The .Vector property gives you a ReadOnlyMemory<float>.
        // -------------------------------------------------------
        AppConfig.PrintSection("A) Single embedding — inspect the vector");

        Embedding<float> embedding = await generator.GenerateAsync("Hello, .NET!");

        AppConfig.PrintInfo($"Vector dimensions : {embedding.Vector.Length}");
        AppConfig.PrintInfo($"First 5 values    : [{string.Join(", ", embedding.Vector.Span[..5].ToArray().Select(v => v.ToString("F4")))}]");
        AppConfig.PrintInfo($"(All values are between -1.0 and +1.0)");

        // -------------------------------------------------------
        // DEMO B: Batch embedding — generate many at once
        //
        //         GenerateAsync(IEnumerable<string>) batches the
        //         inputs in a single API call.  Much more efficient
        //         than calling GenerateAsync in a loop
        //         when you have many texts to embed.
        // -------------------------------------------------------
        AppConfig.PrintSection("B) Batch embedding — generate many vectors at once");

        string[] documents =
        [
            "The dog jumped over the fence.",    // animal action
            "A puppy leaped across the wall.",   // similar animal action
            "Machine learning is fascinating.",  // tech topic
            "Neural networks learn from data.",  // similar tech topic
            "I love pizza with extra cheese.",   // food topic
            "Spaghetti carbonara is delicious."  // similar food topic
        ];

        GeneratedEmbeddings<Embedding<float>> batchResult =
            await generator.GenerateAsync(documents);

        AppConfig.PrintInfo($"Generated {batchResult.Count} embeddings");
        AppConfig.PrintInfo($"Usage: {batchResult.Usage?.InputTokenCount} input tokens");

        // -------------------------------------------------------
        // DEMO C: Semantic similarity matrix
        //
        //         Compare every pair of sentences using cosine similarity.
        //         This visually shows which sentences are semantically close.
        // -------------------------------------------------------
        AppConfig.PrintSection("C) Semantic similarity — which sentences are close?");

        // Pick a few pairs to compare.
        var pairs = new[]
        {
            (0, 1, "dog vs puppy (should be HIGH)"),
            (2, 3, "ML vs neural nets (should be HIGH)"),
            (4, 5, "pizza vs carbonara (should be HIGH)"),
            (0, 2, "dog vs ML (should be LOW)"),
            (0, 4, "dog vs pizza (should be LOW)")
        };

        foreach (var (i, j, label) in pairs)
        {
            float sim = CosineSimilarity(
                batchResult[i].Vector.Span,
                batchResult[j].Vector.Span);

            // Colour-code: green for high, red for low.
            Console.ForegroundColor = sim > 0.80f ? ConsoleColor.Green
                : sim > 0.65f ? ConsoleColor.Yellow
                : ConsoleColor.Red;

            Console.WriteLine($"  {sim:F4}  [{label}]");
            Console.ResetColor();
        }

        // -------------------------------------------------------
        // DEMO D: Finding the most similar document to a query
        //
        //         This is the core of semantic search.
        //         In production you'd store vectors in a vector DB
        //         (Qdrant, Azure AI Search, pgvector…) instead of
        //         computing this in memory.
        // -------------------------------------------------------
        AppConfig.PrintSection("D) Find most similar document to a query");

        string query = "dog running fast";
        Embedding<float> queryEmbedding = await generator.GenerateAsync(query);

        AppConfig.PrintInfo($"Query: \"{query}\"");
        Console.WriteLine();

        var results = documents
            .Select((doc, idx) => (
                Document: doc,
                Score: CosineSimilarity(queryEmbedding.Vector.Span, batchResult[idx].Vector.Span)
            ))
            .OrderByDescending(x => x.Score)
            .ToList();

        foreach (var (doc, score) in results)
        {
            Console.ForegroundColor = score > 0.75f ? ConsoleColor.Green : ConsoleColor.Gray;
            Console.WriteLine($"  {score:F4}  {doc}");
            Console.ResetColor();
        }

        AppConfig.PrintInfo("\nThe highest-scoring document should be the 'puppy' sentence.");
        AppConfig.PrintSuccess("Example 08 complete!");
    }
}
