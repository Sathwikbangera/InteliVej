using System.Net.Http.Headers;
using AiDarSearchApi.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.WriteIndented = true;
    });

// CORS support
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Register HttpClient
builder.Services.AddSingleton<HttpClient>(_ =>
{
    var client = new HttpClient();
    client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AiPoweredClient", "1.0"));
    client.Timeout = TimeSpan.FromSeconds(60);
    return client;
});

// Register our services
builder.Services.AddSingleton<AIMcpClientService>();
builder.Services.AddSingleton<QueryPreprocessor>();
builder.Services.AddSingleton<AiSearchService>();
builder.Services.AddSingleton<ConversationStore>();

// Add logging
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Information);

// Add Swagger for API documentation
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "AI-Powered Search API",
        Version = "v1",
        Description = "An API that uses Azure OpenAI to intelligently route queries to MCP tools"
    });
});

var app = builder.Build();

// Configure middleware
app.UseCors();

// Enable Swagger in all environments
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "AI-Powered Search API v1");
    c.RoutePrefix = string.Empty; // Serve Swagger UI at root
});

app.MapControllers();

// Welcome endpoint
app.MapGet("/", () => Results.Redirect("/swagger"));

Console.WriteLine("===========================================");
Console.WriteLine("AI-Powered Search API Starting...");
Console.WriteLine("===========================================");
Console.WriteLine($"Swagger UI: http://localhost:5001");
Console.WriteLine($"Health Check: http://localhost:5001/api/search/health");
Console.WriteLine($"AI Search: POST http://localhost:5001/api/search/ai-search");
Console.WriteLine($"Chat: POST http://localhost:5001/api/search/chat");
Console.WriteLine("===========================================");

await app.RunAsync();
