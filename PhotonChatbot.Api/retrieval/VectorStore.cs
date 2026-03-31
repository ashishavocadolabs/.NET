using System.Text.Json;

namespace PhotonChatbot.Api.Retrieval
{
    public class VectorStore
    {
        private static readonly object Lock = new();
        private static List<VectorEntry>? _entries;
        private static string StorePath => Path.Combine(RagConfig.VectorStoreDir, $"{RagConfig.CollectionName}.json");

        private static void EnsureLoaded()
        {
            if (_entries != null) return;
            lock (Lock)
            {
                if (_entries != null) return;
                Directory.CreateDirectory(RagConfig.VectorStoreDir);

                if (File.Exists(StorePath))
                {
                    var json = File.ReadAllText(StorePath);
                    _entries = JsonSerializer.Deserialize<List<VectorEntry>>(json) ?? new List<VectorEntry>();
                }
                else
                {
                    _entries = new List<VectorEntry>();
                }
            }
        }

        private static void SaveToDisk()
        {
            Directory.CreateDirectory(RagConfig.VectorStoreDir);
            var json = JsonSerializer.Serialize(_entries, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(StorePath, json);
        }

        public static int Count()
        {
            EnsureLoaded();
            return _entries!.Count;
        }

        public static HashSet<string> GetIndexedHashes()
        {
            EnsureLoaded();
            return _entries!.Select(e => e.FileHash).Where(h => !string.IsNullOrEmpty(h)).ToHashSet();
        }

        public static void RemoveByHash(string fileHash)
        {
            EnsureLoaded();
            lock (Lock)
            {
                _entries!.RemoveAll(e => e.FileHash == fileHash);
                SaveToDisk();
            }
        }

        public static void UpsertChunks(List<DocumentChunk> chunks)
        {
            if (chunks.Count == 0) return;
            EnsureLoaded();

            lock (Lock)
            {
                var hashGroups = chunks.GroupBy(c => c.FileHash);
                var existingHashes = GetIndexedHashes();

                var allTexts = chunks.Select(c => c.Text).ToList();
                // Include existing texts in vocabulary for better IDF
                allTexts.AddRange(_entries!.Select(e => e.Text));
                EmbeddingManager.BuildVocabulary(allTexts);

                var embeddings = EmbeddingManager.EmbedTexts(chunks.Select(c => c.Text).ToList());

                foreach (var group in hashGroups)
                {
                    if (existingHashes.Contains(group.Key))
                        _entries!.RemoveAll(e => e.FileHash == group.Key);

                    int i = 0;
                    foreach (var chunk in group)
                    {
                        var globalIdx = chunks.IndexOf(chunk);
                        _entries!.Add(new VectorEntry
                        {
                            Id = $"{chunk.FileHash}_{chunk.ChunkIndex}",
                            Text = chunk.Text,
                            Source = chunk.Source,
                            FileHash = chunk.FileHash,
                            ChunkIndex = chunk.ChunkIndex,
                            Embedding = embeddings[globalIdx]
                        });
                        i++;
                    }
                }

                SaveToDisk();
            }
        }

        public static List<(string Text, string Source, double Distance)> Query(float[] queryEmbedding, int nResults)
        {
            EnsureLoaded();
            if (_entries!.Count == 0) return new List<(string, string, double)>();

            var scored = _entries
                .Select(e => (
                    e.Text,
                    e.Source,
                    Distance: 1.0 - EmbeddingManager.CosineSimilarity(queryEmbedding, e.Embedding)
                ))
                .OrderBy(x => x.Distance)
                .Take(nResults)
                .ToList();

            return scored;
        }

        public static Dictionary<string, object> GetStoreStats()
        {
            EnsureLoaded();
            var hashes = GetIndexedHashes();
            return new Dictionary<string, object>
            {
                ["total_chunks"] = _entries!.Count,
                ["total_documents"] = hashes.Count
            };
        }

        public static void Reset()
        {
            lock (Lock)
            {
                _entries = new List<VectorEntry>();
                if (File.Exists(StorePath))
                    File.Delete(StorePath);
            }
        }
    }

    public class VectorEntry
    {
        public string Id { get; set; } = "";
        public string Text { get; set; } = "";
        public string Source { get; set; } = "";
        public string FileHash { get; set; } = "";
        public int ChunkIndex { get; set; }
        public float[] Embedding { get; set; } = Array.Empty<float>();
    }
}