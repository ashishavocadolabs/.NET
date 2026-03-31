namespace PhotonChatbot.Api.Retrieval
{
    public class TextChunker
    {
        private static readonly string[] Separators = { "\n\n", "\n", ". ", " ", "" };

        public static List<DocumentChunk> ChunkDocuments(List<DocumentChunk> documents)
        {
            var chunks = new List<DocumentChunk>();

            foreach (var doc in documents)
            {
                var textChunks = SplitText(doc.Text, RagConfig.ChunkSize, RagConfig.ChunkOverlap);

                for (int idx = 0; idx < textChunks.Count; idx++)
                {
                    chunks.Add(new DocumentChunk
                    {
                        Text = textChunks[idx],
                        Source = doc.Source,
                        FileHash = doc.FileHash,
                        ChunkIndex = idx
                    });
                }
            }

            return chunks;
        }

        private static List<string> SplitText(string text, int chunkSize, int chunkOverlap)
        {
            if (text.Length <= chunkSize)
                return new List<string> { text };

            return RecursiveSplit(text, Separators, chunkSize, chunkOverlap);
        }

        private static List<string> RecursiveSplit(string text, string[] separators, int chunkSize, int chunkOverlap)
        {
            var result = new List<string>();

            if (text.Length <= chunkSize)
            {
                if (!string.IsNullOrWhiteSpace(text))
                    result.Add(text);
                return result;
            }

            var separator = separators.Length > 0 ? separators[0] : "";
            var remainingSeparators = separators.Length > 1 ? separators[1..] : Array.Empty<string>();

            string[] splits;
            if (string.IsNullOrEmpty(separator))
            {
                splits = text.Select(c => c.ToString()).ToArray();
            }
            else
            {
                splits = text.Split(separator);
            }

            var currentChunk = "";

            foreach (var split in splits)
            {
                var piece = currentChunk.Length > 0 ? separator + split : split;

                if ((currentChunk + piece).Length <= chunkSize)
                {
                    currentChunk += piece;
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(currentChunk))
                    {
                        if (currentChunk.Length > chunkSize && remainingSeparators.Length > 0)
                            result.AddRange(RecursiveSplit(currentChunk, remainingSeparators, chunkSize, chunkOverlap));
                        else
                            result.Add(currentChunk);
                    }

                    if (chunkOverlap > 0 && currentChunk.Length > chunkOverlap)
                        currentChunk = currentChunk[^chunkOverlap..] + separator + split;
                    else
                        currentChunk = split;
                }
            }

            if (!string.IsNullOrWhiteSpace(currentChunk))
            {
                if (currentChunk.Length > chunkSize && remainingSeparators.Length > 0)
                    result.AddRange(RecursiveSplit(currentChunk, remainingSeparators, chunkSize, chunkOverlap));
                else
                    result.Add(currentChunk);
            }

            return result;
        }
    }
}