using PhotonChatbot.Api.Core;
using PhotonChatbot.Api.Retrieval;
using PhotonChatbot.Api.Services;
using PhotonChatbot.Api.Pipelines;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<AuthService>();
builder.Services.AddSingleton<ShippingService>();
builder.Services.AddSingleton<CoreOrchestrator>();

var app = builder.Build();

app.UseStaticFiles();
app.MapControllers();

// Auto-ingest knowledge base on startup
try
{
    var result = IngestionPipeline.IngestDocuments();
    app.Logger.LogInformation("Startup ingestion: {Message}", result.GetValueOrDefault("message"));
}
catch (Exception ex)
{
    app.Logger.LogError(ex, "Startup ingestion failed");
}

app.Run();
