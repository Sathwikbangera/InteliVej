using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using System.Text.Json;
using AIDarSearchMCP.Tools;

namespace AIDarSearchMCP.Controllers;

/// <summary>
/// Custom MCP controller that returns plain JSON instead of SSE format
/// This makes it easier for clients to consume the API
/// </summary>
[ApiController]
[Route("mcp-json")]
public class McpJsonController : ControllerBase
{
    private readonly ILogger<McpJsonController> _logger;
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _config;

    public McpJsonController(ILogger<McpJsonController> logger, HttpClient httpClient, IConfiguration config)
    {
        _logger = logger;
        _httpClient = httpClient;
        _config = config;
    }

    [HttpPost]
    public async Task<IActionResult> HandleRequest([FromBody] JsonElement request)
    {
        try
        {
            _logger.LogInformation("MCP JSON Request: {Request}", request.ToString());

            // Parse the JSON-RPC request
            var method = request.GetProperty("method").GetString();
            var id = request.TryGetProperty("id", out var idProp) ? idProp.GetInt32() : 0;

            // Handle different MCP methods
            var result = method switch
            {
                "tools/list" => await HandleToolsList(),
                "tools/call" => await HandleToolsCall(request.GetProperty("params")),
                _ => throw new Exception($"Unknown method: {method}")
            };

            // Return plain JSON response
            var response = new
            {
                jsonrpc = "2.0",
                result = result,
                id = id
            };

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling MCP request");

            var errorResponse = new
            {
                jsonrpc = "2.0",
                error = new
                {
                    code = -32000,
                    message = ex.Message
                },
                id = 0
            };

            return StatusCode(500, errorResponse);
        }
    }

    private async Task<object> HandleToolsList()
    {
        // Return list of all available tools
        var tools = new object[]
        {
            new
            {
                name = "search_dar_locations",
                description = "Search DAR locations for autocomplete suggestions with postnr",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        query = new
                        {
                            description = "Search query (e.g., 'Vejnavn', 'Street name')",
                            type = "string"
                        },
                        postnr = new
                        {
                            description = "Postal number (postnr) to filter results",
                            type = "string"
                        },
                        limit = new
                        {
                            description = "Maximum number of results (default: 20)",
                            type = "integer",
                            @default = 20
                        }
                    },
                    required = new[] { "query" }
                }
            },
            new
            {
                name = "get_spell_correction",
                description = "Get spelling corrections for Danish address queries",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        query = new
                        {
                            description = "Query text to check for spelling corrections (e.g., 'Koopen' -> 'København')",
                            type = "string"
                        }
                    },
                    required = new[] { "query" }
                }
            },
            new
            {
                name = "get_spell_suggestion",
                description = "Get spelling suggestions for Danish address queries",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        query = new
                        {
                            description = "Query text to check for spelling suggestions (e.g., 'Kooben' -> 'København')",
                            type = "string"
                        }
                    },
                    required = new[] { "query" }
                }
            }
        };

        return new { tools };
    }

    private async Task<object> HandleToolsCall(JsonElement paramsElement)
    {
        var toolName = paramsElement.GetProperty("name").GetString();
        var arguments = paramsElement.GetProperty("arguments");

        _logger.LogInformation("Calling tool: {ToolName}", toolName);

        object result = toolName switch
        {
            "search_dar_locations" => await CallSearchDarLocations(arguments),
            "get_spell_correction" => await CallGetSpellCorrection(arguments),
            "get_spell_suggestion" => await CallGetSpellSuggestion(arguments),
            _ => throw new Exception($"Unknown tool: {toolName}")
        };

        // For search_dar_locations, return JSON object directly
        if (toolName == "search_dar_locations")
        {
            return new
            {
                content = new[]
                {
                    new
                    {
                        type = "text",
                        text = JsonSerializer.Serialize(result, new JsonSerializerOptions
                        {
                            WriteIndented = true
                        })
                    }
                }
            };
        }

        // For other tools, return text as-is
        return new
        {
            content = new[]
            {
                new
                {
                    type = "text",
                    text = result.ToString()
                }
            }
        };
    }

    private async Task<object> CallSearchDarLocations(JsonElement arguments)
    {
        var query = arguments.GetProperty("query").GetString();
var postnr = arguments.TryGetProperty("postnr", out var p)
    ? p.GetString()
    : null;
        var limit = arguments.TryGetProperty("limit", out var limitProp) ? limitProp.GetInt32() : 20;

        var tool = new SearchDarLocationsTool(_config, _httpClient);
        return await tool.AutocompleteAsync(query!, postnr, limit);
    }

   
    private async Task<string> CallGetSpellCorrection(JsonElement arguments)
    {
        var query = arguments.GetProperty("query").GetString();

        var tool = new SearchDarLocationsTool(_config, _httpClient);
        return await tool.GetSpellingCorrectionsAsync(query!);
    }

    private async Task<string> CallGetSpellSuggestion(JsonElement arguments)
    {
        var query = arguments.GetProperty("query").GetString();

        var tool = new SearchDarLocationsTool(_config, _httpClient);
        return await tool.GetSpellingSuggestionsAsync(query!);
    }
}
