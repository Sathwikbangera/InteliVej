using AiDarSearchApi.Data;
using AiDarSearchApi.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

///////// In Program.cs
var app = builder.Build();

// Configure API Key
const string API_KEY_NAME = "X-API-KEY";
var apiKey = builder.Configuration["AppSettings:ApiKey"];

app.Use(async (context, next) =>
{
    if (!context.Request.Headers.TryGetValue(API_KEY_NAME, out var extractedApiKey))
    {
        context.Response.StatusCode = 401;
        await context.Response.WriteAsync("API Key is missing");
        return;
    }

    if (!apiKey.Equals(extractedApiKey))
    {
        context.Response.StatusCode = 403;
        await context.Response.WriteAsync("Unauthorized client");
        return;
    }

    await next();
});
//////
app.MapControllers();
app.Run();


// Services
builder.Services.AddHttpClient<IDarClient, DarClient>();
builder.Services.AddSingleton<ILLMService, AzureOpenAIService>();
builder.Services.AddSingleton<IReranker, AiRerankerService>();

// DB
builder.Services.AddDbContext<AiDarDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
