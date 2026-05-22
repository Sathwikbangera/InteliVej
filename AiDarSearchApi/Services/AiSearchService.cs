using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AiDarSearchApi.Services
{

    /// <summary>
    /// AI-powered search service that uses Azure OpenAI to intelligently decide
    /// which MCP tools to call based on user queries
    /// </summary>
    public class AiSearchService
    {
        private readonly AzureOpenAIClient _azureClient;
        private readonly ChatClient _chatClient;
        private readonly AIMcpClientService _mcpClient;
        private readonly ILogger<AiSearchService> _logger;

        public AiSearchService(
            IConfiguration config,
            AIMcpClientService mcpClient,
            ILogger<AiSearchService> logger)
        {
            var endpoint = config["AzureOpenAI:Endpoint"]
                ?? throw new ArgumentNullException("AzureOpenAI:Endpoint is required");
            var apiKey = config["AzureOpenAI:ApiKey"]
                ?? throw new ArgumentNullException("AzureOpenAI:ApiKey is required");
            var deploymentName = config["AzureOpenAI:DeploymentName"]
                ?? throw new ArgumentNullException("AzureOpenAI:DeploymentName is required");

            _azureClient = new AzureOpenAIClient(new Uri(endpoint), new AzureKeyCredential(apiKey));
            _chatClient = _azureClient.GetChatClient(deploymentName);
            _mcpClient = mcpClient;
            _logger = logger;
        }

        /// <summary>
        /// Handle a natural language query using AI to decide which MCP tools to call
        /// </summary>
        public async Task<AiSearchResult> HandleQueryAsync(string userQuery, string? postnr = null, CancellationToken ct = default)
        {
            _logger.LogInformation("=== AI Search Query: {Query} ===", userQuery);

            var strategy = ClassifyQuery(userQuery);
            _logger.LogInformation("Search strategy: {Strategy}", strategy);

            if (strategy == SearchStrategy.DirectSearch)
                return await SearchDirectAsync(userQuery, postnr, ct);

            if (strategy == SearchStrategy.SpellThenSearch)
                return await SpellThenSearchAsync(userQuery, postnr, ct);

            try
            {
                // 1. Get available MCP tools
                var mcpTools = await _mcpClient.ListToolsAsync(ct);
                _logger.LogInformation("Available MCP tools: {Count}", mcpTools.Count);

                // 2. Build chat messages with system prompt
                var messages = new List<ChatMessage>
            {
                new SystemChatMessage(BuildSystemPrompt(postnr)),
                new UserChatMessage(userQuery)
            };

                // 3. Create chat options with MCP tools
                var chatOptions = new ChatCompletionOptions();
                foreach (var tool in mcpTools)
                {
                    chatOptions.Tools.Add(tool.ToChatTool());
                }

                // 4. Initial AI call
                var response = await _chatClient.CompleteChatAsync(messages, chatOptions, ct);
                var responseMessage = response.Value;

                _logger.LogInformation("AI Response: FinishReason={Reason}, ToolCalls={Count}",
                    responseMessage.FinishReason,
                    responseMessage.ToolCalls.Count);

                // Track tool execution for debugging
                var toolExecutions = new List<ToolExecution>();

                // 5. Handle tool calls in a loop (AI might call multiple tools)
                int maxIterations = 5; // Prevent infinite loops
                int iteration = 0;

                while (responseMessage.ToolCalls.Count > 0 && iteration < maxIterations)
                {
                    iteration++;
                    _logger.LogInformation("=== Tool Call Iteration {Iteration} ===", iteration);

                    // Add assistant message with tool calls
                    messages.Add(new AssistantChatMessage(responseMessage));

                    // Execute each tool call via MCP
                    foreach (var toolCall in responseMessage.ToolCalls)
                    {
                        _logger.LogInformation("Calling MCP tool: {ToolName}", toolCall.FunctionName);
                        _logger.LogInformation("Arguments: {Args}", toolCall.FunctionArguments.ToString());
                        // Parse arguments
                        var argsDict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
                            toolCall.FunctionArguments.ToString());
                        try
                        {


                            // Call MCP tool
                            var toolResult = await _mcpClient.CallToolAsync(
                                toolCall.FunctionName,
                                argsDict,
                                ct);

                            _logger.LogInformation("Tool result: {Result}", toolResult);

                            // Track execution
                            toolExecutions.Add(new ToolExecution
                            {
                                ToolName = toolCall.FunctionName,
                                Arguments = argsDict,
                                Result = toolResult
                            });

                            // Add tool result to conversation
                            messages.Add(new ToolChatMessage(toolCall.Id, toolResult));
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error calling MCP tool {ToolName}", toolCall.FunctionName);

                            var errorMsg = $"Error calling tool: {ex.Message}";
                            messages.Add(new ToolChatMessage(toolCall.Id, errorMsg));

                            toolExecutions.Add(new ToolExecution
                            {
                                ToolName = toolCall.FunctionName,
                                Arguments = argsDict,
                                Result = errorMsg,
                                Error = ex.Message
                            });
                        }
                    }

                    // Get next AI response
                    response = await _chatClient.CompleteChatAsync(messages, chatOptions, ct);
                    responseMessage = response.Value;

                    _logger.LogInformation("AI Response: FinishReason={Reason}, ToolCalls={Count}",
                        responseMessage.FinishReason,
                        responseMessage.ToolCalls.Count);
                }

                // 6. Extract final answer
                var finalAnswer = responseMessage.Content[0].Text;
                _logger.LogInformation("Final Answer: {Answer}", finalAnswer);

                // Deduplicate tool executions - keep only the latest result for each unique tool
                var uniqueToolExecutions = toolExecutions
                    .GroupBy(t => t.ToolName)
                    .Select(g => g.Last())
                    .ToList();

                return new AiSearchResult
                {
                    Success = true,
                    Answer = finalAnswer,
                    ToolExecutions = uniqueToolExecutions,
                    TotalIterations = iteration
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in AI search");
                return new AiSearchResult
                {
                    Success = false,
                    Answer = $"Error: {ex.Message}",
                    ToolExecutions = new List<ToolExecution>()
                };
            }
        }

        private enum SearchStrategy { AiLoop, DirectSearch, SpellThenSearch }

        private static SearchStrategy ClassifyQuery(string query)
        {
            var trimmed = query.Trim();
            if (Regex.IsMatch(trimmed, @"^\d{4}$"))
                return SearchStrategy.DirectSearch;
            if (trimmed.Length >= 5 && trimmed.Any(char.IsDigit))
                return SearchStrategy.DirectSearch;
            if (trimmed.Length < 4)
                return SearchStrategy.SpellThenSearch;
            return SearchStrategy.AiLoop;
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

        private async Task<AiSearchResult> SearchDirectAsync(string query, string? postnr, CancellationToken ct)
        {
            try
            {
                var args = BuildMcpArgs(new { query, postnr, limit = 20 });
                var result = await _mcpClient.CallToolAsync("search_dar_locations", args, ct);
                return new AiSearchResult
                {
                    Success = true,
                    Answer = string.Empty,
                    ToolExecutions = new List<ToolExecution>
                    {
                        new ToolExecution { ToolName = "search_dar_locations", Arguments = args, Result = result }
                    },
                    TotalIterations = 0
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in direct search");
                return new AiSearchResult { Success = false, Answer = $"Error: {ex.Message}", ToolExecutions = new List<ToolExecution>() };
            }
        }

        private async Task<AiSearchResult> SpellThenSearchAsync(string query, string? postnr, CancellationToken ct)
        {
            var executions = new List<ToolExecution>();
            try
            {
                var spellArgs = BuildMcpArgs(new { query });
                var corrected = await _mcpClient.CallToolAsync("get_spell_suggestions", spellArgs, ct);
                executions.Add(new ToolExecution { ToolName = "get_spell_suggestion", Arguments = spellArgs, Result = corrected });

                var searchTerm = string.IsNullOrWhiteSpace(corrected) ? query : corrected.Trim('"', '\'', ' ');
                var searchArgs = BuildMcpArgs(new { query = searchTerm, postnr, limit = 20 });
                var searchResult = await _mcpClient.CallToolAsync("search_dar_locations", searchArgs, ct);
                executions.Add(new ToolExecution { ToolName = "search_dar_locations", Arguments = searchArgs, Result = searchResult });

                return new AiSearchResult
                {
                    Success = true,
                    Answer = string.Empty,
                    ToolExecutions = executions,
                    TotalIterations = 1
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in spell-then-search");
                return new AiSearchResult { Success = false, Answer = $"Error: {ex.Message}", ToolExecutions = executions };
            }
        }

        private string BuildSystemPrompt(string? postnr)
        {
            var postnrContext = !string.IsNullOrEmpty(postnr)
                ? $", postnr=\"{postnr}\""
                : "";

            return $"""
You are an intelligent assistant that helps users search for Danish addresses and locations.

Available tools:
- search_dar_locations: Autocomplete Danish addresses via the DAR API. Always pass postnr when available.
- get_spell_suggestion: Returns the most likely correct Danish spelling for a query.
- get_spell_correction: Returns a corrected spelling for a clearly misspelled Danish query.

Rules:
1. For queries with 5+ characters and no digits, call search_dar_locations directly.
2. For queries under 5 characters or clearly misspelled, call get_spell_suggestion first, then search_dar_locations with the result.
3. If search_dar_locations returns only vejnavn (street name) type results with no addresses, call get_spell_suggestion and search again.
4. Always feed the output of get_spell_suggestion into search_dar_locations — never return suggestions without searching.
5. If no results are found, ask the user to provide a postal code.

### Few-shot examples

**Example 1 — clear address with house number**
User: "Vesterbrogade 10"
→ search_dar_locations(query="Vesterbrogade 10"{postnrContext})
→ Return the matching addresses with street, number, postal code, and city.

**Example 2 — misspelled city name**
User: "Koopenhavn"
→ get_spell_suggestion(query="Koopenhavn") → "København"
→ search_dar_locations(query="København"{postnrContext})
→ Return addresses in København.

**Example 3 — short ambiguous query (under 5 characters)**
User: "Kbn"
→ get_spell_suggestion(query="Kbn") → "København"
→ search_dar_locations(query="København"{postnrContext})
→ Return addresses in København.

Final answer:
1. Short, structured, suitable for display in a UI.
2. Show maximum 10 entries.
3. If no addresses found, ask the user to enter a postal code.
4. Always answer in ENGLISH.
""";

        }
    }

    /// <summary>
    /// Result from AI-powered search
    /// </summary>
    public class AiSearchResult
    {
        public bool Success { get; set; }
        public string Answer { get; set; } = string.Empty;
        public List<ToolExecution> ToolExecutions { get; set; } = new();
        public int TotalIterations { get; set; }
    }

    /// <summary>
    /// Record of a tool execution
    /// </summary>
    public class ToolExecution
    {
        public string ToolName { get; set; } = string.Empty;
        public Dictionary<string, JsonElement>? Arguments { get; set; }
        public string Result { get; set; } = string.Empty;
        public string? Error { get; set; }
    }

}
