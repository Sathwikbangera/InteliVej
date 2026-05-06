# CLAUDE.md — AIDarSearchMCP

## What This Project Is

An **HTTP MCP (Model Context Protocol) server** written in C# (.NET 10) that exposes tools for:

- **Danish address search** via the free [DataForsyningen DAR API](https://api.dataforsyningen.dk/)
- **Spelling correction/suggestion** for Danish addresses via Azure OpenAI

The server can be published as a self-contained NuGet MCP package (`AIDarSearchMCP`, v0.1.0-beta).

GitHub repo: https://github.com/Sathwikbangera/DARMCPserver

---

## Project Structure

```
AIDarSearchMCP/
├── Program.cs                  # ASP.NET Core startup — registers tools, CORS, MCP endpoints
├── AIDarSearchMCP.csproj       # NuGet/MCP package config, dependencies
├── appsettings.json            # Azure OpenAI credentials (⚠️ hardcoded — do not commit)
├── Controllers/
│   └── McpJsonController.cs    # Custom JSON endpoint (/mcp-json), plain JSON
├── Tools/
│   └── SearchDarLocationsTool.cs  # All working tools live here
├── .mcp/
│   └── server.json             # MCP package metadata (streamable-http transport)
├── .vscode/
│   └── mcp.json                # VS Code MCP server registration → /mcp-json
└── TEST_JSON_ENDPOINT.md       # cURL examples for manual testing
```

> **Missing:** There is no root `README.md`. The `.csproj` includes it in the NuGet package definition, so one should be created before publishing.

---

## Build & Run

**Prerequisites:** .NET 10.0 SDK, Azure OpenAI resource (for spell tools)

```bash
dotnet restore
dotnet build
dotnet run          # starts on http://localhost:5000
```

Startup output:
```
===========================================
MCP Server Started
===========================================
SSE Endpoint:  POST http://localhost:5000/mcp
JSON Endpoint: POST http://localhost:5000/mcp-json
===========================================
```

**Publish as single-file executable:**
```bash
dotnet publish -c Release -r win-x64
```
Supports: `win-x64`, `win-arm64`, `osx-arm64`, `linux-x64`, `linux-arm64`, `linux-musl-x64`

---

## MCP Endpoints

| Endpoint | Format | Use for |
|----------|--------|---------|
| `POST /mcp` | SSE (`event: message\ndata: ...`) | Standard MCP clients (Claude Desktop, etc.) |
| `POST /mcp-json` | Plain JSON | Custom clients, easy debugging |

Both accept JSON-RPC 2.0: `{"jsonrpc":"2.0","method":"tools/list","params":{},"id":1}`

---

## Available Tools

### `search_dar_locations`
Autocomplete search for Danish addresses via DataForsyningen.

**Parameters:**
- `query` (string, required) — search term
- `postnr` (string, optional) — postal code to narrow results
- `limit` (int, default 20) — max results

**Calls:** `https://api.dataforsyningen.dk/autocomplete?q=...&fuzzy=true&per_side=...`

Returns two result types: `vejnavn` (street names) and `adresse` (full address with lat/lon).

---

### `get_spell_correction`
Corrects misspelled Danish address/place name using Azure OpenAI.

**Parameters:** `query` (string)

Example: `"Koopen"` → `"København"`

Falls back to the original query if Azure OpenAI is not configured.

---

### `get_spell_suggestions`
Suggests likely Danish address spellings using Azure OpenAI.

**Parameters:** `query` (string)

Similar to correction but returns multiple suggestions. Filters numeric-only results.

---

## Configuration

### Azure OpenAI (`appsettings.json`)

```json
{
  "AzureOpenAI": {
    "Endpoint": "https://<your-resource>.openai.azure.com/",
    "ApiKey": "<your-key>",
    "Model": "<deployment-name>"
  }
}
```

Used by `SearchDarLocationsTool` for spell correction/suggestion. If absent, spell tools return the original query unchanged.

> ⚠️ The current `appsettings.json` has a real API key committed to the repo. Rotate it and use environment variables or user secrets instead.

---

## Dependencies (NuGet)

| Package | Version | Purpose |
|---------|---------|---------|
| `ModelContextProtocol` | 0.5.0-preview.1 | MCP server framework |
| `ModelContextProtocol.AspNetCore` | 0.5.0-preview.1 | ASP.NET Core integration |
| `Azure.AI.OpenAI` | 2.1.0 | Spell correction via Azure OpenAI |
| `Microsoft.Extensions.Hosting` | 8.0.1 | DI and hosting |

---

## Known Issues

1. **API key in source control** — `appsettings.json` contains a real Azure OpenAI key. Use `dotnet user-secrets` or environment variables for secrets.

2. **No root `README.md`** — the `.csproj` bundles it into the NuGet package but the file doesn't exist. The project will fail `dotnet pack` without it.

---

## Quick Test (cURL)

```bash
# List available tools
curl -X POST http://localhost:5000/mcp-json \
  -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","method":"tools/list","params":{},"id":1}'

# Search Danish addresses
curl -X POST http://localhost:5000/mcp-json \
  -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","method":"tools/call","params":{"name":"search_dar_locations","arguments":{"query":"Vesterbrogade","limit":5}},"id":2}'

# Spell correction
curl -X POST http://localhost:5000/mcp-json \
  -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","method":"tools/call","params":{"name":"get_spell_correction","arguments":{"query":"Koopenhavn"}},"id":3}'
```
