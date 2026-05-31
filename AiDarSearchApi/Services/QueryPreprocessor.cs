using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AiDarSearchApi.Services;

public class QueryPreprocessor
{
    private readonly ChatClient _chatClient;
    private readonly ILogger<QueryPreprocessor> _logger;

    public QueryPreprocessor(IConfiguration config, ILogger<QueryPreprocessor> logger)
    {
        _logger = logger;
        var endpoint   = config["AzureOpenAI:Endpoint"]        ?? throw new ArgumentNullException("AzureOpenAI:Endpoint");
        var apiKey     = config["AzureOpenAI:ApiKey"]           ?? throw new ArgumentNullException("AzureOpenAI:ApiKey");
        var deployment = config["AzureOpenAI:DeploymentName"]   ?? throw new ArgumentNullException("AzureOpenAI:DeploymentName");

        var azureClient = new AzureOpenAIClient(new Uri(endpoint), new AzureKeyCredential(apiKey));
        _chatClient = azureClient.GetChatClient(deployment);
    }

    public async Task<List<string>> ExpandQueryAsync(string originalQuery, CancellationToken ct = default)
    {
        if (originalQuery.Length <= 2)
            return new List<string> { originalQuery };

        try
        {
            var messages = new List<ChatMessage>
            {
                new SystemChatMessage("""
                    You are a Danish address search assistant.
                    Given a user search input, return ONLY a raw JSON array of 3-4 search variant strings
                    that expand or correct the query for Danish address autocomplete.
                    Rules:
                    - Always include the original query as one variant
                    - Add likely full Danish city/street names that match or start with the input
                    - Correct obvious misspellings
                    - No explanation, no markdown, no code fences — only a raw JSON array
                    Example input: cop
                    Example output: ["cop","copenhagen","københavn","copholm"]
                    """),
                new UserChatMessage(originalQuery)
            };

            var response = await _chatClient.CompleteChatAsync(messages, cancellationToken: ct);
            var raw = response.Value.Content[0].Text ?? string.Empty;

            // Strip markdown code fences if model adds them despite instructions
            var cleaned = Regex.Replace(raw, @"```(?:json)?\s*|\s*```", "").Trim();

            var variants = JsonSerializer.Deserialize<List<string>>(cleaned);
            if (variants == null || variants.Count == 0)
                return new List<string> { originalQuery };

            var result = variants
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(4)
                .ToList();

            if (!result.Contains(originalQuery, StringComparer.OrdinalIgnoreCase))
                result.Insert(0, originalQuery);

            _logger.LogInformation("Expanded '{Query}' → [{Variants}]", originalQuery, string.Join(", ", result));
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Query expansion failed for '{Query}', falling back to original", originalQuery);
            return new List<string> { originalQuery };
        }
    }
}
