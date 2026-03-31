using PhotonChatbot.Api.Retrieval;

namespace PhotonChatbot.Api.Pipelines
{
    public class IngestionPipeline
    {
        public static Dictionary<string, object> IngestDocuments(bool force = false)
        {
            var documents = DocumentLoader.LoadDocuments();

            if (documents.Count == 0)
            {
                return new Dictionary<string, object>
                {
                    ["status"] = "no_documents",
                    ["message"] = "No .txt files found in knowledge_base/",
                    ["files_processed"] = 0,
                    ["chunks_created"] = 0
                };
            }

            List<DocumentChunk> newDocuments;
            if (!force)
            {
                var existingHashes = VectorStore.GetIndexedHashes();
                newDocuments = documents.Where(d => !existingHashes.Contains(d.FileHash)).ToList();
            }
            else
            {
                newDocuments = documents;
            }

            if (newDocuments.Count == 0)
            {
                var stats = VectorStore.GetStoreStats();
                return new Dictionary<string, object>
                {
                    ["status"] = "up_to_date",
                    ["message"] = "All documents already indexed. No new files to process.",
                    ["files_processed"] = 0,
                    ["chunks_created"] = 0,
                    ["total_chunks"] = stats["total_chunks"],
                    ["total_documents"] = stats["total_documents"]
                };
            }

            var chunks = TextChunker.ChunkDocuments(newDocuments);
            VectorStore.UpsertChunks(chunks);

            var finalStats = VectorStore.GetStoreStats();
            var fileNames = newDocuments.Select(d => d.Source).ToList();

            return new Dictionary<string, object>
            {
                ["status"] = "success",
                ["message"] = $"Ingested {newDocuments.Count} file(s) into vector store.",
                ["files_processed"] = newDocuments.Count,
                ["files"] = fileNames,
                ["chunks_created"] = chunks.Count,
                ["total_chunks"] = finalStats["total_chunks"],
                ["total_documents"] = finalStats["total_documents"]
            };
        }
    }
}