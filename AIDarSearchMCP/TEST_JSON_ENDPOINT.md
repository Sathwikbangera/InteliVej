# Testing the JSON MCP Endpoint

## Overview

The server now has **TWO** MCP endpoints:

1. **`/mcp`** - Standard SSE format (original)
   - Returns: `event: message\ndata: {...}`
   - Requires headers: `Accept: application/json, text/event-stream`

2. **`/mcp-json`** - Plain JSON format (NEW)
   - Returns: `{...}` (pure JSON)
   - Requires headers: `Content-Type: application/json`

## How to Use

### 1. Restart the Server

```bash
dotnet run
```

You should see:
```
===========================================
MCP Server Started
===========================================
SSE Endpoint:  POST http://localhost:5000/mcp
JSON Endpoint: POST http://localhost:5000/mcp-json
===========================================
```

### 2. Test with cURL

**List Tools (JSON):**
```bash
curl -X POST http://localhost:5000/mcp-json \
  -H "Content-Type: application/json" \
  -d '{"jsonrpc":"2.0","method":"tools/list","params":{},"id":1}'
```

**Expected Response:**
```json
{
  "jsonrpc": "2.0",
  "result": {
    "tools": [
      {
        "name": "get_weather_alerts",
        "description": "Get weather alerts for a US state",
        "inputSchema": { ... }
      },
      {
        "name": "search_dar_locations",
        "description": "Search DAR locations...",
        "inputSchema": { ... }
      },
      {
        "name": "get_spell_suggestion",
        "description": "Get spelling suggestions...",
        "inputSchema": { ... }
      }
    ]
  },
  "id": 1
}
```

**Call Weather Tool:**
```bash
curl -X POST http://localhost:5000/mcp-json \
  -H "Content-Type: application/json" \
  -d '{
    "jsonrpc": "2.0",
    "method": "tools/call",
    "params": {
      "name": "get_weather_alerts",
      "arguments": {
        "state": "CA"
      }
    },
    "id": 2
  }'
```

**Call Search DAR Tool:**
```bash
curl -X POST http://localhost:5000/mcp-json \
  -H "Content-Type: application/json" \
  -d '{
    "jsonrpc": "2.0",
    "method": "tools/call",
    "params": {
      "name": "search_dar_locations",
      "arguments": {
        "query": "Vesterbro",
        "postnr": "1620",
        "limit": 5
      }
    },
    "id": 3
  }'
```

## Update Your Client

Now update your client to use `/mcp-json` instead of `/mcp`:

**In appsettings.json:**
```json
{
  "McpServer": {
    "Url": "http://localhost:5000/mcp-json"
  }
}
```

**No need to parse SSE anymore!** Your client can now directly deserialize the JSON response:

```csharp
var responseText = await httpResponse.Content.ReadAsStringAsync(ct);
var mcpResponse = JsonSerializer.Deserialize<McpResponse<T>>(responseText, ...);
// Works directly! No SSE parsing needed.
```

## Benefits

✅ **Simpler Client**: No SSE parsing required
✅ **Standard JSON**: Works with any HTTP client
✅ **Better Debugging**: Easy to read responses
✅ **Backward Compatible**: Original `/mcp` endpoint still works

## Notes

- Both endpoints use the same underlying tools
- Both support the same MCP protocol
- Only difference is response format (SSE vs JSON)
