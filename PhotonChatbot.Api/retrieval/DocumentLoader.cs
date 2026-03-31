using System.Security.Cryptography;
using System.Text;

namespace PhotonChatbot.Api.Retrieval
{
    public class DocumentLoader
    {
        private static string FileHash(string filepath)
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(filepath);
            var hash = sha.ComputeHash(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        public static List<DocumentChunk> LoadDocuments()
        {
            var documents = new List<DocumentChunk>();
            var kbDir = RagConfig.KnowledgeBaseDir;

            if (!Directory.Exists(kbDir))
            {
                Directory.CreateDirectory(kbDir);
                return documents;
            }

            var files = Directory.GetFiles(kbDir, "*.*", SearchOption.AllDirectories)
                .Where(f => RagConfig.SupportedExtensions.Contains(Path.GetExtension(f).ToLower()))
                .OrderBy(f => f)
                .ToList();

            foreach (var filepath in files)
            {
                var relPath = Path.GetRelativePath(kbDir, filepath);
                string content;
                try
                {
                    content = File.ReadAllText(filepath, Encoding.UTF8).Trim();
                }
                catch (DecoderFallbackException)
                {
                    content = File.ReadAllText(filepath, Encoding.Latin1).Trim();
                }

                if (string.IsNullOrEmpty(content)) continue;

                documents.Add(new DocumentChunk
                {
                    Text = content,
                    Source = relPath,
                    FileHash = FileHash(filepath)
                });
            }

            return documents;
        }
    }

    public class DocumentChunk
    {
        public string Text { get; set; } = "";
        public string Source { get; set; } = "";
        public string FileHash { get; set; } = "";
        public int ChunkIndex { get; set; }
    }
}