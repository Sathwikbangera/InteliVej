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
        → QueryPreprocessor.ExpandQueryAsync()       (Azure OpenAI → 3–4 query variants)
        → AIMcpClientService.CallToolAsync() × N     (parallel, one per variant)
            → HTTP POST to localhost:5000/mcp-json (JSON-RPC 2.0)
            → search_dar_locations → DataForsyningen DAR API
        → Flatten + deduplicate by address ID (fallback: tekst)
        → ResultReranker.Rerank()                    (starts-with > contains > char-overlap)
        → Return top 20 results
    → Response: { success, answer: "", toolExecutions[], iterations: 0 }
    → UI parses toolExecutions[0].result (DarResponseItem[] JSON)
    → Autocomplete dropdown populated; "Found N matches" shown for 3 seconds
```

### Key Architectural Decisions

**Deterministic pipeline (main path)**: `AiSearchService.HandleQueryAsync` uses `QueryPreprocessor` to generate variants, calls `search_dar_locations` via `AIMcpClientService` in parallel for each variant, deduplicates, and reranks — no agentic loop. The old agentic loop lives in `HandleChatAsync` (wired to `/api/Search/chat`, kept for future use).

**Tool deduplication**: `AiSearchService` deduplicates tool execution results by tool name, keeping only the latest result per tool. This matters when the AI calls the same tool multiple times across iterations.

**Frontend parses tool results**: `Index.razor` extracts structured address data by finding the `search_dar_locations` entry in `toolExecutions[].result` (raw JSON string). The `answer` field is always empty in pipeline mode and is not rendered.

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

`Index.razor` uses component-level private fields for all state. Search is debounced 400ms. `LocationMap.razor` is a standalone OpenLayers 8.2.0 component wired into `Index.razor` — it accepts `Latitude`/`Longitude` parameters and defaults to Denmark center (56.2639, 9.5018). It renders only when a result with non-zero coordinates is selected.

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
