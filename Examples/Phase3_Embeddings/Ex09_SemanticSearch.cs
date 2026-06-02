using Microsoft.Extensions.AI;
using MicrosoftExtensionsAIDemo.Config;

namespace MicrosoftExtensionsAIDemo.Examples.Phase3_Embeddings;

// ============================================================
// EXAMPLE 09 — Semantic Search (In-Memory Vector Store)
// ============================================================
// CONCEPT:
//   Semantic search finds documents by MEANING rather than exact
//   keyword match.  The pipeline is:
//
//     INDEXING (done once):
//       1. Chunk your documents into pieces (sentences / paragraphs).
//       2. Generate an embedding vector for each chunk.
//       3. Store (chunk, vector) pairs in a vector store.
//
//     QUERYING (done per search):
//       1. Generate an embedding for the user's query.
//       2. Find the K chunks whose vectors are closest to the query.
//       3. Return the matching chunks (optionally feed to an LLM for RAG).
//
//   This example builds a tiny in-memory knowledge base about .NET
//   topics and lets you search it semantically.
//
// WHAT TO OBSERVE:
//   • "garbage collection" finds docs about memory management
//     even if those docs never use the word "garbage collection".
//   • Keyword search would miss this; semantic search does not.
//   • This is the foundation of RAG (Retrieval-Augmented Generation).
// ============================================================

public static class Ex09_SemanticSearch
{
    // -------------------------------------------------------
    // A simple in-memory document record.
    //
    // In production you would replace this with a proper vector
    // database (Qdrant, Azure AI Search, pgvector, ChromaDB…).
    // -------------------------------------------------------
    private record KnowledgeChunk(
        int Id,
        string Title,
        string Content,
        float[]? Vector = null   // populated after indexing
    );

    // -------------------------------------------------------
    // A minimal in-memory vector store.
    //
    // Stores indexed chunks and performs brute-force cosine
    // nearest-neighbour search.  Fast enough for <10k docs.
    // For larger corpora use HNSW-based approximate NN.
    // -------------------------------------------------------
    private class InMemoryVectorStore
    {
        private readonly List<(KnowledgeChunk Chunk, float[] Vector)> _store = [];

        public void Add(KnowledgeChunk chunk, float[] vector) =>
            _store.Add((chunk, vector));

        /// <summary>
        /// Returns the top K most similar chunks to the query vector.
        /// </summary>
        public IEnumerable<(KnowledgeChunk Chunk, float Score)> Search(
            float[] queryVector, int topK = 3)
        {
            // Can't use ReadOnlySpan inside lambdas (ref struct restriction),
            // so we pass float[] and convert to span inside the loop.
            var results = new List<(KnowledgeChunk Chunk, float Score)>(_store.Count);
            foreach (var entry in _store)
                results.Add((entry.Chunk, CosineSimilarity(queryVector, entry.Vector)));

            results.Sort((a, b) => b.Score.CompareTo(a.Score));
            return results.Take(topK);
        }

        private static float CosineSimilarity(float[] a, float[] b)
        {
            float dot = 0f, magA = 0f, magB = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                dot  += a[i] * b[i];
                magA += a[i] * a[i];
                magB += b[i] * b[i];
            }
            return dot / (MathF.Sqrt(magA) * MathF.Sqrt(magB));
        }
    }

    public static async Task RunAsync()
    {
        AppConfig.PrintHeader("Example 09 — Semantic Search (In-Memory Vector Store)");

        IEmbeddingGenerator<string, Embedding<float>> embedGen =
            AppConfig.CreateOpenAIClient()
                .GetEmbeddingClient(AppConfig.OpenAIEmbeddingModel)
                .AsIEmbeddingGenerator();

        IChatClient chatClient = AppConfig.CreateOpenAIClient()
            .GetChatClient(AppConfig.OpenAIChatModel)
            .AsIChatClient();

        // -------------------------------------------------------
        // STEP 1: Define knowledge base documents.
        //
        //         In a real app these would be loaded from files,
        //         a database, or a document store.
        // -------------------------------------------------------
        var documents = new[]
        {
            new KnowledgeChunk(1, "Garbage Collection",
                ".NET uses automatic memory management through the Garbage Collector (GC). " +
                "The GC reclaims memory occupied by objects that are no longer accessible. " +
                "It runs in generations: Gen0 (short-lived), Gen1 (medium), Gen2 (long-lived)."),

            new KnowledgeChunk(2, "Async/Await Pattern",
                "The async and await keywords in C# enable asynchronous programming. " +
                "An async method can yield control while waiting for I/O operations, " +
                "preventing threads from blocking and improving application responsiveness."),

            new KnowledgeChunk(3, "Dependency Injection",
                "Dependency Injection (DI) is a design pattern where objects receive their " +
                "dependencies from an external source rather than creating them. .NET has built-in " +
                "DI support through IServiceCollection and the Generic Host."),

            new KnowledgeChunk(4, "LINQ",
                "Language Integrated Query (LINQ) allows querying collections using a unified " +
                "syntax. LINQ works with arrays, lists, databases (EF Core), XML, and more. " +
                "Common operators: Where, Select, GroupBy, OrderBy, FirstOrDefault."),

            new KnowledgeChunk(5, "Records in C#",
                "Records are immutable reference types introduced in C# 9. They support " +
                "value-based equality, positional constructor syntax, and non-destructive mutation " +
                "via the 'with' expression. Great for DTOs and value objects."),

            new KnowledgeChunk(6, "Span<T> and Memory<T>",
                "Span<T> provides a safe, allocation-free view over a contiguous region of memory. " +
                "It is a ref struct, so it cannot be stored on the heap. Memory<T> is the heap-safe " +
                "variant. Both are used for high-performance buffer manipulation without allocations."),

            new KnowledgeChunk(7, "Middleware in ASP.NET Core",
                "ASP.NET Core processes HTTP requests through a middleware pipeline. Each middleware " +
                "can process the request before and after passing it to the next component. " +
                "Middleware is registered with app.Use(), app.Run(), and app.Map()."),

            new KnowledgeChunk(8, "Entity Framework Core",
                "EF Core is an ORM (Object-Relational Mapper) for .NET. It maps C# classes to " +
                "database tables, supports LINQ queries, migrations, and multiple database providers " +
                "including SQL Server, PostgreSQL, SQLite, and more.")
        };

        // -------------------------------------------------------
        // STEP 2: Index the knowledge base (embed all documents).
        //
        //         GenerateAsync handles the whole batch in one call.
        //         Store each (document, vector) pair in our store.
        // -------------------------------------------------------
        AppConfig.PrintSection("Indexing knowledge base...");

        var store = new InMemoryVectorStore();
        var texts = documents.Select(d => $"{d.Title}: {d.Content}").ToList();

        GeneratedEmbeddings<Embedding<float>> embeddings =
            await embedGen.GenerateAsync(texts);

        for (int i = 0; i < documents.Length; i++)
            store.Add(documents[i], embeddings[i].Vector.ToArray());

        AppConfig.PrintSuccess($"Indexed {documents.Length} documents ({embeddings.Usage?.InputTokenCount} tokens).");

        // -------------------------------------------------------
        // STEP 3: Semantic search queries.
        //
        //         Notice how queries use different vocabulary from
        //         the stored text, yet find the right documents.
        // -------------------------------------------------------
        AppConfig.PrintSection("Semantic search demos");

        string[] queries =
        [
            "How does .NET handle memory cleanup?",           // → GC (no exact match)
            "Non-blocking I/O operations in C#",              // → async/await
            "Querying data with lambda expressions",           // → LINQ
            "Immutable data types in modern C#",               // → Records
            "High-performance buffer access without allocating" // → Span<T>
        ];

        foreach (string query in queries)
        {
            Embedding<float> queryEmb = await embedGen.GenerateAsync(query);
            var results = store.Search(queryEmb.Vector.ToArray(), topK: 2).ToList();

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\nQuery: \"{query}\"");
            Console.ResetColor();

            foreach (var (chunk, score) in results)
            {
                Console.ForegroundColor = score > 0.80f ? ConsoleColor.Green : ConsoleColor.Yellow;
                Console.WriteLine($"  {score:F4}  [{chunk.Title}]");
                Console.ResetColor();
                AppConfig.PrintInfo($"         {chunk.Content[..Math.Min(80, chunk.Content.Length)]}...");
            }
        }

        // -------------------------------------------------------
        // STEP 4: RAG — Retrieval-Augmented Generation
        //
        //         The crown jewel of semantic search: feed the
        //         retrieved chunks to the LLM as context, so it
        //         can answer questions grounded in your own data.
        // -------------------------------------------------------
        AppConfig.PrintSection("RAG — Answer a question using retrieved context");

        string ragQuery = "Explain how .NET avoids manual memory management";

        // 1. Retrieve the most relevant chunks.
        Embedding<float> ragEmb = await embedGen.GenerateAsync(ragQuery);
        var ragChunks = store.Search(ragEmb.Vector.ToArray(), topK: 2).ToList();

        // 2. Build the context string from retrieved chunks.
        string context = string.Join("\n\n",
            ragChunks.Select(r => $"[{r.Chunk.Title}]\n{r.Chunk.Content}"));

        AppConfig.PrintInfo($"Question: {ragQuery}");
        AppConfig.PrintInfo($"Using context from: {string.Join(", ", ragChunks.Select(r => r.Chunk.Title))}");
        Console.WriteLine();

        // 3. Send question + context to the LLM.
        var ragMessages = new List<ChatMessage>
        {
            new ChatMessage(ChatRole.System,
                "You are a helpful .NET assistant. Answer the question using ONLY the " +
                "provided context. If the context does not contain enough information, say so."),
            new ChatMessage(ChatRole.User,
                $"Context:\n{context}\n\nQuestion: {ragQuery}")
        };

        Console.ForegroundColor = ConsoleColor.White;
        Console.Write("Answer: ");
        Console.ResetColor();
        await foreach (var update in chatClient.GetStreamingResponseAsync(ragMessages))
        {
            if (update.Text is not null) Console.Write(update.Text);
        }
        Console.WriteLine();

        // -------------------------------------------------------
        // STEP 5: Interactive semantic search REPL
        // -------------------------------------------------------
        AppConfig.PrintSection("Interactive search — type queries (or 'exit')");

        while (true)
        {
            Console.Write("Search: ");
            string? input = Console.ReadLine()?.Trim();

            if (string.IsNullOrWhiteSpace(input)) continue;
            if (input.Equals("exit", StringComparison.OrdinalIgnoreCase)) break;

            Embedding<float> interactiveEmb = await embedGen.GenerateAsync(input);
            var hits = store.Search(interactiveEmb.Vector.ToArray(), topK: 3);

            foreach (var (chunk, score) in hits)
            {
                Console.ForegroundColor = score > 0.78f ? ConsoleColor.Green : ConsoleColor.Yellow;
                Console.WriteLine($"  {score:F4}  [{chunk.Title}]");
                Console.ResetColor();
            }
        }

        AppConfig.PrintSuccess("Example 09 complete!");
    }
}
