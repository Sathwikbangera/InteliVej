namespace AiDarSearchApi.Services
{
    using System.Text;
    using System.Text.Json;
    using OpenAI.Chat;


    /// <summary>
    /// MCP HTTP Client for communicating with the MCP server
    /// </summary>
    public class AIMcpClientService
    {
        private readonly HttpClient _httpClient;
        private readonly string _mcpServerUrl;
        private readonly ILogger<AIMcpClientService> _logger;
        private int _requestId = 0;
        private List<McpToolInfo>? _cachedTools;
        private DateTime _toolsCacheExpiry = DateTime.MinValue;

        public AIMcpClientService(HttpClient httpClient, IConfiguration config, ILogger<AIMcpClientService> logger)
        {
            _httpClient = httpClient;
            _mcpServerUrl = config["McpServer:Url"] ?? "http://localhost:5000/mcp-json";
            _logger = logger;

            // ✅ CRITICAL: MCP streamable-http transport requires these headers
            if (!_httpClient.DefaultRequestHeaders.Contains("Accept"))
            {
                _httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
                _httpClient.DefaultRequestHeaders.Add("Accept", "text/event-stream");
            }
        }

        /// <summary>
        /// List all available MCP tools
        /// </summary>
        public async Task<List<McpToolInfo>> ListToolsAsync(CancellationToken ct = default)
        {
            if (_cachedTools != null && DateTime.UtcNow < _toolsCacheExpiry)
                return _cachedTools;

            try
            {
                var request = new McpRequest
                {
                    Jsonrpc = "2.0",
                    Method = "tools/list",
                    Params = new { },
                    Id = Interlocked.Increment(ref _requestId)
                };

                var response = await SendMcpRequestAsync<McpToolsListResult>(request, ct);
                _cachedTools = response?.Tools ?? new List<McpToolInfo>();
                _toolsCacheExpiry = DateTime.UtcNow.AddMinutes(5);
                return _cachedTools;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listing MCP tools");
                return new List<McpToolInfo>();
            }
        }

        /// <summary>
        /// Call an MCP tool with the given arguments
        /// </summary>
        public async Task<string> CallToolAsync(string toolName, Dictionary<string, JsonElement>? arguments, CancellationToken ct = default)
        {
            try
            {
                // Convert JsonElement arguments to object dictionary
                var args = new Dictionary<string, object>();
                if (arguments != null)
                {
                    foreach (var kvp in arguments)
                    {
                        args[kvp.Key] = ConvertJsonElement(kvp.Value);
                    }
                }

                var request = new McpRequest
                {
                    Jsonrpc = "2.0",
                    Method = "tools/call",
                    Params = new McpToolCallParams
                    {
                        Name = toolName,
                        Arguments = args
                    },
                    Id = Interlocked.Increment(ref _requestId)
                };

                var response = await SendMcpRequestAsync<McpToolResult>(request, ct);

                if (response?.Content != null && response.Content.Count > 0)
                {
                    return response.Content[0].Text;
                }

                return "No result from tool";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error calling MCP tool {ToolName}", toolName);
                throw;
            }
        }

        /// <summary>
        /// Send a generic MCP request and get typed response
        /// </summary>
        private async Task<T?> SendMcpRequestAsync<T>(McpRequest request, CancellationToken ct)
        {
            var json = JsonSerializer.Serialize(request, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            });

            var content = new StringContent(json, Encoding.UTF8, "application/json");

            _logger.LogDebug("MCP Request to {Url}: {Json}", _mcpServerUrl, json);

            var httpResponse = await _httpClient.PostAsync(_mcpServerUrl, content, ct);

            // Log response details for debugging
            _logger.LogDebug("MCP Response Status: {StatusCode}", httpResponse.StatusCode);

            httpResponse.EnsureSuccessStatusCode();

            var responseText = await httpResponse.Content.ReadAsStringAsync(ct);
            _logger.LogDebug("MCP Response: {Response}", responseText);

            var mcpResponse = JsonSerializer.Deserialize<McpResponse<T>>(responseText, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (mcpResponse?.Error != null)
            {
                throw new Exception($"MCP Error: {mcpResponse.Error.Message}");
            }

            return mcpResponse.Result;
        }

        /// <summary>
        /// Convert JsonElement to appropriate object type
        /// </summary>
        private object ConvertJsonElement(JsonElement element)
        {
            return element.ValueKind switch
            {
                JsonValueKind.String => element.GetString() ?? "",
                JsonValueKind.Number => element.TryGetInt32(out var intVal) ? intVal : element.GetDouble(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Array => element.EnumerateArray().Select(ConvertJsonElement).ToList(),
                JsonValueKind.Object => element.EnumerateObject().ToDictionary(p => p.Name, p => ConvertJsonElement(p.Value)),
                _ => element.ToString()
            };
        }
    }

    // ===== MCP Protocol Models =====

    public class McpRequest
    {
        public string Jsonrpc { get; set; } = "2.0";
        public string Method { get; set; } = string.Empty;
        public object? Params { get; set; }
        public int Id { get; set; }
    }

    public class McpResponse<T>
    {
        public string? Jsonrpc { get; set; }
        public T? Result { get; set; }
        public McpError? Error { get; set; }
        public int Id { get; set; }
    }

    public class McpError
    {
        public int Code { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class McpToolCallParams
    {
        public string Name { get; set; } = string.Empty;
        public Dictionary<string, object>? Arguments { get; set; }
    }

    public class McpToolsListResult
    {
        public List<McpToolInfo> Tools { get; set; } = new();
    }

    public class McpToolInfo
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public McpToolInputSchema? InputSchema { get; set; }

        /// <summary>
        /// Convert MCP tool to Azure OpenAI ChatTool format
        /// </summary>
        public ChatTool ToChatTool()
        {
            var functionName = Name;
            var functionDescription = Description ?? "";

            // Build parameters from input schema
            var parameters = BinaryData.FromString(JsonSerializer.Serialize(new
            {
                type = "object",
                properties = InputSchema?.Properties ?? new Dictionary<string, object>(),
                required = InputSchema?.Required ?? new List<string>()
            }));

            return ChatTool.CreateFunctionTool(functionName, functionDescription, parameters);
        }
    }

    public class McpToolInputSchema
    {
        public string? Type { get; set; }
        public Dictionary<string, object>? Properties { get; set; }
        public List<string>? Required { get; set; }
    }

    public class McpToolResult
    {
        public List<McpContent> Content { get; set; } = new();
        public bool? IsError { get; set; }
    }

    public class McpContent
    {
        public string Type { get; set; } = "text";
        public string Text { get; set; } = string.Empty;
    }

    // Extension methods
    public static class McpExtensions
    {
        public static Dictionary<string, object>? ToArgumentsDictionary(this BinaryData functionArguments)
        {
            if (functionArguments == null) return null;

            var json = functionArguments.ToString();
            return JsonSerializer.Deserialize<Dictionary<string, object>>(json);
        }
    }
}