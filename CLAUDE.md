# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

AiDAR is a three-project .NET solution: an ASP.NET Core REST API (`AiDarSearchApi`), a Blazor Server frontend (`AiDarSearchUI`), and an MCP server (`AIDarSearchMCP`). The MCP server must be running before the API.

## Build & Run Commands

```bash
# Restore all dependencies
dotnet restore AiDarSearchApi.sln

# Build entire solution
dotnet build AiDarSearchApi.sln

# Run Backend API (starts on http://localhost:5001, Swagger at /swagger)
cd AiDarSearchApi && dotnet run

# Run Frontend UI (starts on http://localhost:5021, opens browser)
cd AiDarSearchUI && dotnet run

# Run MCP server (must be running before the API)
cd AIDarSearchMCP && dotnet run
# MCP server starts on http://localhost:5000
```

There are no automated tests in this repository.

## Service Port Map

| Service         | Port  | Notes                                  |
|-----------------|-------|----------------------------------------|
| AIDarSearchMCP  | 5000  | MCP server, must start first           |
| AiDarSearchApi  | 5001  | Backend REST API                       |
| AiDarSearchUI   | 5021  | Blazor Server frontend                 |

## Architecture

### Request Flow

```
User types in Index.razor
    → HTTP POST to localhost:5001/api/Search/ai-search
    → SearchController → AiSearchService.HandleQueryAsync()
        → AIMCPClientService.ListToolsAsync()      (fetches tools from MCP server)
        → Azure OpenAI chat completion (tools passed as ChatTool definitions)
        → Loop (max 5 iterations):
            → AI returns tool_calls → AIMCPClientService.CallToolAsync()
                → HTTP POST to localhost:5000/mcp-json (JSON-RPC 2.0)
                → Result injected back into chat messages
        → AI produces final text answer
    → Response: { success, answer, toolExecutions[], iterations }
    → UI parses toolExecutions to extract search_dar_locations results
    → Spelling suggestions rendered as chips from get_spell_suggestions results
```

### Key Architectural Decisions

**MCP as tool bus**: The API does not hard-code tool logic. `AIMCPClientService` dynamically fetches available tools from the MCP server at runtime and converts them into `ChatTool` objects for Azure OpenAI. Adding new tools only requires updating the MCP server.

**Tool deduplication**: `AiSearchService` deduplicates tool execution results by tool name, keeping only the latest result per tool. This matters when the AI calls the same tool multiple times across iterations.

**Frontend parses tool results, not the AI answer**: `Index.razor` extracts structured address data by finding the `search_dar_locations` entry in `toolExecutions[].result` (raw JSON string), not from the AI's natural-language answer. The AI answer is displayed separately in a collapsible side panel.

**MCP Protocol**: JSON-RPC 2.0 over HTTP POST. The MCP server exposes two endpoints:
- `/mcp` — SSE format for standard MCP clients (Claude Desktop)
- `/mcp-json` — Plain JSON-RPC 2.0, used by `AIMCPClientService`

### MCP Tools (from weatherhttpmcp)

| Tool | Purpose |
|------|---------|
| `search_dar_locations` | Autocomplete Danish addresses via `api.dataforsyningen.dk/autocomplete` |
| `get_spell_correction` | Corrects a misspelled Danish address using Azure OpenAI |
| `get_spell_suggestions` | Returns multiple likely spellings using Azure OpenAI |

### Frontend State Management

`Index.razor` uses component-level private fields for all state. Search is debounced 400ms. `LocationMap.razor` is a standalone OpenLayers 8.2.0 component that is defined but **not yet wired into Index.razor** — it accepts `Latitude`/`Longitude` parameters and defaults to Denmark center (56.2639, 9.5018).

## Configuration

**`AiDarSearchApi/appsettings.json`** — requires valid values for:
```json
{
  "McpServer": { "Url": "http://localhost:5000/mcp-json" },
  "AzureOpenAI": {
    "Endpoint": "https://<resource>.openai.azure.com/",
    "ApiKey": "<key>",
    "DeploymentName": "gpt-5-chat-test"
  }
}
```

**`AiDarSearchUI/Program.cs`** — HttpClient base address is hardcoded to `http://localhost:5001`. Change this if the API port changes.

## AIDarSearchMCP Project

Located at `AIDarSearchMCP/` within this solution (targets .NET 10, separate from the .NET 9 API/UI projects). Key files:
- `Tools/SearchDarLocationsTool.cs` — all three MCP tools
- `Controllers/McpJsonController.cs` — custom JSON-RPC 2.0 endpoint handler (`/mcp-json`)
- `appsettings.json` — Azure OpenAI credentials for spell tools (separate config from `AiDarSearchApi`)
