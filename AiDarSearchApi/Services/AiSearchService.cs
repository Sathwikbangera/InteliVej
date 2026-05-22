using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.Text.Json;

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

                return new AiSearchResult
                {
                    Success = true,
                    Answer = finalAnswer,
                    ToolExecutions = toolExecutions,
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

        private string BuildSystemPrompt(string? postnr)
        {
            var postnrContext = !string.IsNullOrEmpty(postnr)
                ? $"\nUser's postal code: {postnr}"
                : "";

            return $"""
You are an intelligent assistant that helps users search for locations.

Available tools:
- search_dar_locations: Search for Danish addresses/locations (use for address queries)
- get_spell_suggestion: Gets spelling suggestions for Danish address queries
- get_spell_correction: gets spelling corrections for Danish address queries
Rules:
1. Analyze the user's query to understand their intent
2. Use search_dar_locations for address/location searches in Denmark
3.1. Use get_spell_suggestion forspelling suggetions
3.2. Use get_spell_correction for spelling corrections
3.3 if a query is not correct use get_spell_correction and later get search_dar_locations 
3.4  if a query is not complete use get_spell_suggestion and later get search_dar_locations 
4. If the query mentions a postal code, pass it to search_dar_locations
5. Always provide clear, helpful responses
6. If no tools match the query, provide a helpful explanation

Priority:
1. first priority is always to search the query in search_dar_locations
2. if no relevent data found use get_spell_correction or get_spell_suggestion and later user the resultant value in search_dar_locations
3. if no relevent data found return only get_spell_suggestion

Examples:
- "Find Vesterbrogade 10" -> Use search_dar_locations
- "Show me addresses in Copenhagen"  Use search_dar_locations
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
