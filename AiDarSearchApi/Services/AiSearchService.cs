using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;
using System.Text.Json;
using System.Text.Json.Serialization;
using AiDarSearchApi.Models;

namespace AiDarSearchApi.Services
{
    public class AiSearchService
    {
        private readonly AzureOpenAIClient _azureClient;
        private readonly ChatClient _chatClient;
        private readonly AIMcpClientService _mcpClient;
        private readonly QueryPreprocessor _preprocessor;
        private readonly ILogger<AiSearchService> _logger;

        private static readonly JsonSerializerOptions _caseInsensitive =
            new() { PropertyNameCaseInsensitive = true };

        private static readonly JsonSerializerOptions _camelCase =
            new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public AiSearchService(
            IConfiguration config,
            AIMcpClientService mcpClient,
            QueryPreprocessor preprocessor,
            ILogger<AiSearchService> logger)
        {
            var endpoint       = config["AzureOpenAI:Endpoint"]      ?? throw new ArgumentNullException("AzureOpenAI:Endpoint is required");
            var apiKey         = config["AzureOpenAI:ApiKey"]         ?? throw new ArgumentNullException("AzureOpenAI:ApiKey is required");
            var deploymentName = config["AzureOpenAI:DeploymentName"] ?? throw new ArgumentNullException("AzureOpenAI:DeploymentName is required");

            _azureClient  = new AzureOpenAIClient(new Uri(endpoint), new AzureKeyCredential(apiKey));
            _chatClient   = _azureClient.GetChatClient(deploymentName);
            _mcpClient    = mcpClient;
            _preprocessor = preprocessor;
            _logger       = logger;
        }

        // ── Search pipeline ────────────────────────────────────────────────────────

        public async Task<AiSearchResult> HandleQueryAsync(
            string userQuery, string? postnr = null, CancellationToken ct = default)
        {
            _logger.LogInformation("=== Pipeline Search: {Query} ===", userQuery);
            try
            {
                // Stage 1: Query expansion
                var variants = await _preprocessor.ExpandQueryAsync(userQuery, ct);

                // Stage 2: Parallel DAR searches
                var searchTasks = variants.Select(v => SearchVariantAsync(v, postnr, ct)).ToList();
                var allResultSets = await Task.WhenAll(searchTasks);

                // Stage 3: Flatten + deduplicate by address ID (fall back to tekst for vejnavn)
                var merged = allResultSets
                    .SelectMany(r => r)
                    .GroupBy(
                        item => item.Data?.Id ?? item.Tekst,
                        StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .ToList();

                _logger.LogInformation("Merged {Count} unique results from {Variants} variants",
                    merged.Count, variants.Count);

                // Stage 4: Rerank
                var ranked = ResultReranker.Rerank(merged, userQuery).Take(20).ToList();

                var json = JsonSerializer.Serialize(ranked, _camelCase);

                return new AiSearchResult
                {
                    Success = true,
                    Answer  = string.Empty,
                    ToolExecutions = new List<ToolExecution>
                    {
                        new ToolExecution
                        {
                            ToolName  = "search_dar_locations",
                            Arguments = BuildMcpArgs(new { query = userQuery, postnr }),
                            Result    = json
                        }
                    },
                    TotalIterations = 0
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in pipeline search");
                return new AiSearchResult
                {
                    Success        = false,
                    Answer         = $"Error: {ex.Message}",
                    ToolExecutions = new List<ToolExecution>()
                };
            }
        }

        private async Task<List<DarResponseItem>> SearchVariantAsync(
            string variant, string? postnr, CancellationToken ct)
        {
            try
            {
                var args = BuildMcpArgs(new { query = variant, postnr, limit = 20 });
                var json = await _mcpClient.CallToolAsync("search_dar_locations", args, ct);

                if (string.IsNullOrWhiteSpace(json) || json == "null")
                    return new List<DarResponseItem>();

                return JsonSerializer.Deserialize<List<DarResponseItem>>(json, _caseInsensitive)
                    ?? new List<DarResponseItem>();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Variant search failed for '{Variant}'", variant);
                return new List<DarResponseItem>();
            }
        }

        private static Dictionary<string, JsonElement> BuildMcpArgs(object obj)
        {
            var json = JsonSerializer.Serialize(obj, new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            });
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.EnumerateObject()
                .ToDictionary(p => p.Name, p => p.Value.Clone());
        }

        // ── Chat (multi-turn, kept for future use) ─────────────────────────────────

        public async Task<ChatResult> HandleChatAsync(
            string userMessage,
            List<ChatMessage> history,
            string? postnr,
            CancellationToken ct = default)
        {
            _logger.LogInformation("Chat message: {Message}", userMessage);
            try
            {
                var mcpTools = await _mcpClient.ListToolsAsync(ct);

                if (history.Count == 0)
                    history.Add(new SystemChatMessage(BuildSystemPrompt(postnr)));

                history.Add(new UserChatMessage(userMessage));

                var chatOptions = new ChatCompletionOptions();
                foreach (var tool in mcpTools)
                    chatOptions.Tools.Add(tool.ToChatTool());

                var response        = await _chatClient.CompleteChatAsync(history, chatOptions, ct);
                var responseMessage = response.Value;

                var toolExecutions = new List<ToolExecution>();
                int iteration      = 0;

                while (responseMessage.ToolCalls.Count > 0 && iteration < 5)
                {
                    iteration++;
                    history.Add(new AssistantChatMessage(responseMessage));

                    foreach (var toolCall in responseMessage.ToolCalls)
                    {
                        var argsDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
                            toolCall.FunctionArguments.ToString());
                        try
                        {
                            var toolResult = await _mcpClient.CallToolAsync(toolCall.FunctionName, argsDict, ct);
                            toolExecutions.Add(new ToolExecution { ToolName = toolCall.FunctionName, Arguments = argsDict, Result = toolResult });
                            history.Add(new ToolChatMessage(toolCall.Id, toolResult));
                        }
                        catch (Exception ex)
                        {
                            var errorMsg = $"Error calling tool: {ex.Message}";
                            toolExecutions.Add(new ToolExecution { ToolName = toolCall.FunctionName, Arguments = argsDict, Result = errorMsg, Error = ex.Message });
                            history.Add(new ToolChatMessage(toolCall.Id, errorMsg));
                        }
                    }

                    response        = await _chatClient.CompleteChatAsync(history, chatOptions, ct);
                    responseMessage = response.Value;
                }

                var answer = responseMessage.Content[0].Text;
                history.Add(new AssistantChatMessage(answer));

                return new ChatResult
                {
                    Answer         = answer,
                    UpdatedHistory = history,
                    ToolExecutions = toolExecutions,
                    TotalIterations = iteration
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in HandleChatAsync");
                return new ChatResult
                {
                    Answer         = $"Sorry, something went wrong: {ex.Message}",
                    UpdatedHistory = history,
                    ToolExecutions = new List<ToolExecution>()
                };
            }
        }

        private string BuildSystemPrompt(string? postnr)
        {
            var postnrContext = !string.IsNullOrEmpty(postnr) ? $", postnr=\"{postnr}\"" : "";

            return $"""
You are an intelligent assistant that helps users search for Danish addresses and locations.

Available tools:
- search_dar_locations: Autocomplete Danish addresses via the DAR API. Always pass postnr when available.
- get_spell_suggestion: Returns the most likely correct Danish spelling for a query.
- get_spell_correction: Returns a corrected spelling for a clearly misspelled Danish query.

### Few-shot examples

**Example 1 — clear address with house number**
User: "Vesterbrogade 10"
→ search_dar_locations(query="Vesterbrogade 10"{postnrContext})

**Example 2 — misspelled city name**
User: "Koopenhavn"
→ get_spell_suggestion(query="Koopenhavn") → "København"
→ search_dar_locations(query="København"{postnrContext})

**Example 3 — short ambiguous query**
User: "Kbn"
→ get_spell_suggestion(query="Kbn") → "København"
→ search_dar_locations(query="København"{postnrContext})

Final answer: short, structured, max 10 entries, always in ENGLISH.
""";
        }
    }

    public class AiSearchResult
    {
        public bool Success { get; set; }
        public string Answer { get; set; } = string.Empty;
        public List<ToolExecution> ToolExecutions { get; set; } = new();
        public int TotalIterations { get; set; }
    }

    public class ChatResult
    {
        public string Answer { get; set; } = string.Empty;
        public List<ChatMessage> UpdatedHistory { get; set; } = new();
        public List<ToolExecution> ToolExecutions { get; set; } = new();
        public int TotalIterations { get; set; }
    }

    public class ToolExecution
    {
        public string ToolName { get; set; } = string.Empty;
        public Dictionary<string, JsonElement>? Arguments { get; set; }
        public string Result { get; set; } = string.Empty;
        public string? Error { get; set; }
    }
}
