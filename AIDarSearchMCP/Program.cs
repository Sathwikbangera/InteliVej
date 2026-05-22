using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.AspNetCore;
using AIDarSearchMCP.Tools;
using System.Net.Http.Headers;

var builder = WebApplication.CreateBuilder(args);

// ✅ Add CORS support
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// ✅ Add Controllers and JSON support (fixes 406 error)
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.WriteIndented = false;
    });

//Add MCP
builder.Services.AddMcpServer()
    .WithHttpTransport((options) =>
    {
        options.Stateless = true;
    })
    .WithTools<SearchDarLocationsTool>();

builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

builder.Services.AddHttpContextAccessor();

// Register HttpClient without base address for DAR API and other general use
builder.Services.AddSingleton<HttpClient>(_ =>
{
    var client = new HttpClient();
    client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AIDarSearchMCP", "1.0"));
    return client;
});

var app = builder.Build();

// ✅ Enable CORS
app.UseCors();

// ✅ Enable controllers (required for MCP to work properly)
app.MapControllers();

// Map MCP endpoints:
// 1. /mcp - Standard MCP streamable-http transport (returns SSE format)
// 2. /mcp-json - Custom plain JSON endpoint (easier for clients)
app.MapMcp(pattern: "/mcp");
app.MapGet("/health", () => new { status = "healthy" });

Console.WriteLine("===========================================");
Console.WriteLine("MCP Server Started");
Console.WriteLine("===========================================");
Console.WriteLine("SSE Endpoint:  POST http://localhost:5000/mcp");
Console.WriteLine("JSON Endpoint: POST http://localhost:5000/mcp-json");
Console.WriteLine("===========================================");

await app.RunAsync();
