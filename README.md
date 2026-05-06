# AiDAR — AI-Powered Danish Address Search

An intelligent address search application using Azure OpenAI and the Model Context Protocol (MCP) to provide natural-language Danish address lookup with spelling correction.

## Stack

- **Backend**: ASP.NET Core 9, Azure OpenAI SDK
- **Frontend**: Blazor Server, MudBlazor 8
- **Map**: OpenLayers 8.2
- **AI Tool Layer**: MCP (Model Context Protocol) via external HTTP MCP server

## Prerequisites

- .NET 9 SDK
- Access to an Azure OpenAI resource with a deployed GPT model
- The [`weatherhttpmcp`](../AIWorkspace/weatherhttpmcp) MCP server (requires .NET 10 SDK)

## Quick Start

Start all three services in order:

```bash
# 1. MCP Server (port 5000)
cd C:\Users\saaba\AIWorkspace\weatherhttpmcp
dotnet run

# 2. Backend API (port 5001)
cd AiDarSearchApi
dotnet run

# 3. Frontend UI (port 5021)
cd AiDarSearchUI
dotnet run
```

Then open http://localhost:5021 in your browser.

## Configuration

Edit `AiDarSearchApi/appsettings.json` with your Azure OpenAI credentials:

```json
{
  "AzureOpenAI": {
    "Endpoint": "https://<your-resource>.openai.azure.com/",
    "ApiKey": "<your-api-key>",
    "DeploymentName": "<your-deployment-name>"
  }
}
```

The MCP server has its own `appsettings.json` (`weatherhttpmcp/appsettings.json`) that also requires Azure OpenAI credentials for its spelling tools.

## API

**Swagger UI**: http://localhost:5001/swagger

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/api/search/ai-search` | POST | AI-powered address search |
| `/api/search/chat` | POST | Conversational search |
| `/api/search/health` | GET | Health check |

### Example Request

```json
POST /api/search/ai-search
{
  "query": "Koopen",
  "postnr": "1050"
}
```

### Example Response

```json
{
  "success": true,
  "answer": "Did you mean København? Here are matching addresses...",
  "toolExecutions": [
    {
      "tool": "get_spell_correction",
      "arguments": { "input": "Koopen" },
      "result": "København"
    },
    {
      "tool": "search_dar_locations",
      "arguments": { "query": "København", "postnr": "1050" },
      "result": "[{...address data...}]"
    }
  ],
  "iterations": 2
}
```

## How It Works

The API uses an agentic AI loop:

1. User query is sent to Azure OpenAI with MCP tools available (Danish address search, spell correction)
2. The AI decides which tools to call and in what order
3. Tool calls are forwarded to the MCP server, which queries the [DataForsyningen DAR API](https://api.dataforsyningen.dk)
4. Results are fed back to the AI (up to 5 iterations)
5. The AI produces a final answer; the UI extracts structured address data from tool results
