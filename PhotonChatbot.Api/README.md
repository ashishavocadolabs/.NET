# PhotonChatbot (.NET 8.0)

This project is a C#/.NET 8.0 port of the original PHOTON-CHATBOT Python application.

## Structure
- `Core` — Core orchestration logic
- `KnowledgeBase` — Knowledge base management
- `Models` — Data models and constants
- `Pipelines` — Data pipelines
- `Retrieval` — Retrieval and RAG logic
- `Services` — Business and API services
- `Static` — Static files
- `Tools` — Utility tools
- `VectorStore` — Vector database management

## Getting Started
1. Open the solution in Visual Studio or VS Code.
2. Run `dotnet restore` and `dotnet build`.
3. Start the API with `dotnet run --project PhotonChatbot.Api`.
4. Test the API at `https://localhost:<port>/api/chatbot/ping`.

## Next Steps
- Port logic from Python modules into the corresponding C# classes.
- Implement endpoints in `ChatbotController`.
- Replace TODOs with actual business logic.

---
This is a work in progress. Replace placeholders as you migrate features.
