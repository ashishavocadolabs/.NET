namespace PhotonChatbot.Api.Retrieval
{
    /// <summary>
    /// TF-IDF based embedding manager for small knowledge bases.
    /// Provides vector representations for semantic search without requiring external models.
    /// </summary>
    public class EmbeddingManager
    {
        private static readonly object Lock = new();
        private static Dictionary<string, int>? _vocabulary;
        private static Dictionary<string, double>? _idfValues;
        private static int _vectorSize;

        public static void BuildVocabulary(List<string> allTexts)
        {
            lock (Lock)
            {
                var wordSet = new HashSet<string>();
                var docFreq = new Dictionary<string, int>();
                int totalDocs = allTexts.Count;

                foreach (var text in allTexts)
                {
                    var words = Tokenize(text);
                    var uniqueWords = new HashSet<string>(words);

                    foreach (var word in uniqueWords)
                    {
                        wordSet.Add(word);
                        docFreq[word] = docFreq.GetValueOrDefault(word, 0) + 1;
                    }
                }

                var vocab = new Dictionary<string, int>();
                int idx = 0;
                foreach (var word in wordSet.OrderBy(w => w))
                {
                    vocab[word] = idx++;
                }

                _vocabulary = vocab;
                _vectorSize = vocab.Count;

                _idfValues = new Dictionary<string, double>();
                foreach (var (word, df) in docFreq)
                {
                    _idfValues[word] = Math.Log((double)(totalDocs + 1) / (df + 1)) + 1.0;
                }
            }
        }

        public static List<float[]> EmbedTexts(List<string> texts)
        {
            if (_vocabulary == null || _vocabulary.Count == 0)
                BuildVocabulary(texts);

            return texts.Select(t => EmbedSingle(t)).ToList();
        }

        public static float[] EmbedQuery(string query)
        {
            if (_vocabulary == null || _vocabulary.Count == 0)
                return Array.Empty<float>();

            return EmbedSingle(query);
        }

        private static float[] EmbedSingle(string text)
        {
            var words = Tokenize(text);
            var tf = new Dictionary<string, int>();

            foreach (var w in words)
                tf[w] = tf.GetValueOrDefault(w, 0) + 1;

            var vector = new float[_vectorSize];
            int maxTf = tf.Values.Count > 0 ? tf.Values.Max() : 1;

            foreach (var (word, count) in tf)
            {
                if (_vocabulary!.TryGetValue(word, out var idx))
                {
                    double tfNorm = 0.5 + 0.5 * count / maxTf;
                    double idf = _idfValues!.GetValueOrDefault(word, 1.0);
                    vector[idx] = (float)(tfNorm * idf);
                }
            }

            // L2 normalize
            double norm = 0;
            foreach (var v in vector) norm += v * v;
            norm = Math.Sqrt(norm);

            if (norm > 0)
            {
                for (int i = 0; i < vector.Length; i++)
                    vector[i] = (float)(vector[i] / norm);
            }

            return vector;
        }

        private static List<string> Tokenize(string text)
        {
            var lower = text.ToLowerInvariant();
            var words = new List<string>();
            var current = new System.Text.StringBuilder();

            foreach (var c in lower)
            {
                if (char.IsLetterOrDigit(c))
                {
                    current.Append(c);
                }
                else if (current.Length > 0)
                {
                    var word = current.ToString();
                    if (word.Length > 1 && !StopWords.Contains(word))
                        words.Add(word);
                    current.Clear();
                }
            }

            if (current.Length > 1)
            {
                var word = current.ToString();
                if (!StopWords.Contains(word))
                    words.Add(word);
            }

            return words;
        }

        public static double CosineSimilarity(float[] a, float[] b)
        {
            if (a.Length == 0 || b.Length == 0) return 0;

            int minLen = Math.Min(a.Length, b.Length);
            double dot = 0, normA = 0, normB = 0;

            for (int i = 0; i < minLen; i++)
            {
                dot += a[i] * b[i];
                normA += a[i] * a[i];
                normB += b[i] * b[i];
            }

            for (int i = minLen; i < a.Length; i++) normA += a[i] * a[i];
            for (int i = minLen; i < b.Length; i++) normB += b[i] * b[i];

            var denom = Math.Sqrt(normA) * Math.Sqrt(normB);
            return denom > 0 ? dot / denom : 0;
        }

        private static readonly HashSet<string> StopWords = new()
        {
            "the", "is", "at", "of", "on", "and", "a", "to", "in", "it",
            "for", "with", "as", "was", "are", "be", "has", "had", "have",
            "this", "that", "an", "by", "or", "not", "but", "from", "they",
            "we", "you", "he", "she", "its", "my", "if", "do", "no", "so",
            "up", "out", "can", "will", "all", "been", "when", "who", "what"
        };
    }
}