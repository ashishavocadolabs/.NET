namespace PhotonChatbot.Api.Retrieval
{
    public class RagRetriever
    {
        private static string? DetectTargetSource(string query)
        {
            var q = query.ToLower().Trim();
            var sourceMap = new (string[] Phrases, string File)[]
            {
                (new[] { "spot rate request", "spot rate", "spot request" }, "Spot Rate Request.txt"),
                (new[] { "rate request", "rate shopping" }, "Rate Request.txt"),
                (new[] { "dashboard", "analytics dashboard", "logistics dashboard" }, "Dashboard.txt"),
                (new[] { "report module", "report", "reports" }, "Report_Module.txt"),
                (new[] { "shipment module", "ship a box", "mass shipping", "sap shipping" }, "Shipment_Module.txt"),
                (new[] { "get quote", "quote module" }, "Get Quote.txt"),
            };

            foreach (var (phrases, file) in sourceMap)
            {
                foreach (var phrase in phrases)
                {
                    if (q.Contains(phrase))
                        return file;
                }
            }
            return null;
        }

        public static List<RetrievalResult> Retrieve(string query, int topK = 0)
        {
            if (topK <= 0) topK = RagConfig.TopKResults;

            if (VectorStore.Count() == 0) return new List<RetrievalResult>();

            var queryEmbedding = EmbeddingManager.EmbedQuery(query);
            var fetchCount = Math.Min(topK * 3, VectorStore.Count());
            var results = VectorStore.Query(queryEmbedding, fetchCount);

            var retrieved = new List<RetrievalResult>();
            var seenTexts = new HashSet<string>();
            var targetSource = DetectTargetSource(query);

            foreach (var (text, source, distance) in results)
            {
                var textKey = text.Length > 120 ? text[..120] : text;
                if (seenTexts.Contains(textKey)) continue;
                seenTexts.Add(textKey);

                // ChromaDB cosine distance: 0=identical, 2=opposite
                var score = 1.0 - (distance / 2.0);
                if (score < RagConfig.SimilarityThreshold) continue;

                if (targetSource != null)
                {
                    if (source == targetSource)
                        score += 0.15;
                    else
                        score -= 0.05;
                }

                retrieved.Add(new RetrievalResult
                {
                    Text = text,
                    Source = source,
                    Score = Math.Round(score, 4)
                });
            }

            retrieved.Sort((a, b) => b.Score.CompareTo(a.Score));
            return retrieved.Take(topK).ToList();
        }

        public static string BuildContext(string query, int topK = 0)
        {
            if (topK <= 0) topK = RagConfig.TopKResults;
            var results = Retrieve(query, topK);
            if (results.Count == 0) return "";

            var sourceGroups = new Dictionary<string, List<RetrievalResult>>();
            var seenTexts = new HashSet<string>();

            foreach (var r in results)
            {
                var textKey = r.Text.Length > 100 ? r.Text[..100] : r.Text;
                if (seenTexts.Contains(textKey)) continue;
                seenTexts.Add(textKey);

                if (!sourceGroups.ContainsKey(r.Source))
                    sourceGroups[r.Source] = new List<RetrievalResult>();
                sourceGroups[r.Source].Add(r);
            }

            var contextParts = new List<string>();
            foreach (var (source, chunks) in sourceGroups)
            {
                var docName = Path.GetFileNameWithoutExtension(source).Replace("_", " ");
                var avgScore = Math.Round(chunks.Average(c => c.Score), 4);
                var section = $"=== DOCUMENT: {docName} (Relevance: {avgScore}) ===";
                foreach (var chunk in chunks)
                    section += $"\n{chunk.Text}";
                contextParts.Add(section);
            }

            return "\n\n" + string.Join("\n\n", contextParts);
        }
    }

    public class RetrievalResult
    {
        public string Text { get; set; } = "";
        public string Source { get; set; } = "";
        public double Score { get; set; }
    }
}