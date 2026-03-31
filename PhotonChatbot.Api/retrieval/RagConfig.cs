namespace PhotonChatbot.Api.Retrieval
{
    public static class RagConfig
    {
        public static string KnowledgeBaseDir { get; set; } = "knowledge_base";
        public static string VectorStoreDir { get; set; } = Path.Combine("vector_store", "local_db");
        public static string EmbeddingModel { get; set; } = "all-MiniLM-L6-v2";
        public static int ChunkSize { get; set; } = 512;
        public static int ChunkOverlap { get; set; } = 64;
        public static string CollectionName { get; set; } = "photon_knowledge";
        public static int TopKResults { get; set; } = 8;
        public static double SimilarityThreshold { get; set; } = 0.35;
        public static string[] SupportedExtensions { get; set; } = { ".txt" };

        public static void LoadFromConfiguration(IConfiguration config)
        {
            KnowledgeBaseDir = config["Rag:KnowledgeBaseDir"] ?? KnowledgeBaseDir;
            VectorStoreDir = config["Rag:VectorStoreDir"] ?? VectorStoreDir;
            EmbeddingModel = config["Rag:EmbeddingModel"] ?? EmbeddingModel;
            ChunkSize = config.GetValue("Rag:ChunkSize", ChunkSize);
            ChunkOverlap = config.GetValue("Rag:ChunkOverlap", ChunkOverlap);
            CollectionName = config["Rag:CollectionName"] ?? CollectionName;
            TopKResults = config.GetValue("Rag:TopK", TopKResults);
            SimilarityThreshold = config.GetValue("Rag:SimilarityThreshold", SimilarityThreshold);
        }
    }
}