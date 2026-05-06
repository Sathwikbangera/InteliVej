using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Server;
using Microsoft.Extensions.Configuration;
using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;

namespace AIDarSearchMCP.Tools;

public class DarCandidate
{
    [JsonPropertyName("type")]
    public string Type { get; set; }

    [JsonPropertyName("tekst")]
    public string Tekst { get; set; }

    [JsonPropertyName("caretpos")]
    public int Caretpos { get; set; }

    [JsonPropertyName("data")]
    public DarData Data { get; set; }
}

public class DarData
{
    // For full address results (type: "adresse")
    [JsonPropertyName("id")]
    public string DARid { get; set; }

    [JsonPropertyName("vejnavn")]
    public string Vejnavn { get; set; }

    [JsonPropertyName("husnr")]
    public string Husnr { get; set; }

    [JsonPropertyName("postnr")]
    public string Postnr { get; set; }

    [JsonPropertyName("postnrnavn")]
    public string By { get; set; }

    [JsonPropertyName("x")]
    public double Lat { get; set; }

    [JsonPropertyName("y")]
    public double Lon { get; set; }

    // For street name results (type: "vejnavn")
    [JsonPropertyName("navn")]
    public string Navn { get; set; }

    [JsonPropertyName("href")]
    public string Href { get; set; }
}

public class DarSearchResult
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("data")]
    public List<DarCandidate> Data { get; set; }

    [JsonPropertyName("error")]
    public string Error { get; set; }

    [JsonPropertyName("query")]
    public string Query { get; set; }

    [JsonPropertyName("postnr")]
    public string Postnr { get; set; }
}

[McpServerToolType]
public sealed class SearchDarLocationsTool
{
    private readonly ChatClient _chatClient;
    private readonly HttpClient _httpClient;

    public SearchDarLocationsTool(IConfiguration config, HttpClient httpClient)
    {
        _httpClient = httpClient;

        // Read from appsettings.json (optional - only if Azure OpenAI is configured)
        var endpoint = config["AzureOpenAI:Endpoint"];
        var apiKey = config["AzureOpenAI:ApiKey"];
        var deploymentName = config["AzureOpenAI:Model"] ?? "gpt-4o-mini";

        if (!string.IsNullOrEmpty(endpoint) && !string.IsNullOrEmpty(apiKey))
        {
            var azureClient = new AzureOpenAIClient(new Uri(endpoint), new AzureKeyCredential(apiKey));
            _chatClient = azureClient.GetChatClient(deploymentName);
        }
    }

    // [McpServerTool(Name = "search_dar_locations"), Description("Search DAR locations for autocomplete suggestions with postnr")]
    // public async Task<string> AutocompleteAsync(
    //     [Description("Search query (e.g., 'Vejnavn', 'Street name')")] string query,
    //     [Description("Postal number (postnr) to filter results")] string postnr,
    //     [Description("Maximum number of results (default: 20)")] int limit = 20)
    // {
    //     try
    //     {
    //         var url = $"https://api.dataforsyningen.dk/autocomplete?q={Uri.EscapeDataString(query)}%{postnr}&fuzzy=true&per_side={limit}";
    //         Console.WriteLine($"[DAR] Fetching URL: {url}");

    //         var response = await _httpClient.GetStringAsync(url);

    //         var results = JsonSerializer.Deserialize<List<DarCandidate>>(response, new JsonSerializerOptions
    //         {
    //             PropertyNameCaseInsensitive = true
    //         });

    //         if (results == null || !results.Any())
    //         {
    //             return $"No DAR locations found for query '{query}' and postnr '{postnr}'";
    //         }

    //         // Return formatted JSON string
    //         return JsonSerializer.Serialize(results, new JsonSerializerOptions
    //         {
    //             WriteIndented = true
    //         });
    //     }
    //     catch (HttpRequestException ex)
    //     {
    //         Console.WriteLine($"[DAR] HTTP request failed: {ex.Message}");
    //         return $"Error fetching DAR locations: {ex.Message}";
    //     }
    //     catch (JsonException ex)
    //     {
    //         Console.WriteLine($"[DAR] JSON parsing failed: {ex.Message}");
    //         return $"Error parsing DAR response: {ex.Message}";
    //     }
    //     catch (Exception ex)
    //     {
    //         Console.WriteLine($"[DAR] Unexpected error: {ex.Message}");
    //         return $"Unexpected error: {ex.Message}";
    //     }
    // }
 [McpServerTool(Name = "search_dar_locations"), Description("Search DAR locations for autocomplete suggestions")]
    public async Task<object> AutocompleteAsync(
        [Description("Search query (e.g., 'Vejnavn', 'Street name')")] string query,
        [Description("Postal number (postnr) to filter results if not found pass random (1 to 9)")] string? postnr,
        [Description("Maximum number of results (default: 20)")] int limit = 20)
    {
        try
        {
            var url = $"https://api.dataforsyningen.dk/autocomplete?q={Uri.EscapeDataString(query)}%{postnr}&fuzzy=true&per_side={limit}";
            Console.WriteLine($"[DAR] Fetching URL: {url}");

            var response = await _httpClient.GetStringAsync(url);
           // Console.WriteLine($"[DAR] Raw API Response:\n{response}");

            var results = JsonSerializer.Deserialize<List<DarCandidate>>(response, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (results == null)
            {
                Console.WriteLine("[DAR] Deserialization returned null, returning null");
                return null;
            }

            if (!results.Any())
            {
                Console.WriteLine("[DAR] No results found, returning null");
                return null;
            }

            // Check the type of results
            var firstResult = results.First();

           
            // If type is "vejnavn" - return street name format
             if (firstResult.Type == "vejnavn")
            {
                var vejnavnResults = results.Select(r => new
                {
                    data = new
                    {
                        id = (string?)null,
                        displayLabel = r.Tekst,
                        vejnavn = r.Data?.Navn,
                        husnr = (string?)null,
                        postnr = (string?)null,
                        postnrnavn = (string?)null,
                        lat = 0.0,
                        lon = 0.0
                    },
                    tekst = r.Tekst,
                    type = r.Type
                }).ToList();

                //var jsonOutput = JsonSerializer.Serialize(vejnavnResults, new JsonSerializerOptions { WriteIndented = true });
               // Console.WriteLine($"[DAR] Found {vejnavnResults.Count} street name results:\n{jsonOutput}");
                return vejnavnResults;
            }
            else  // If type is "adresse" - return full address data
            {
                // Check if address data has required fields
                bool hasValidAddressData = results.Any(r => r.Data != null &&
                    (!string.IsNullOrEmpty(r.Data.DARid) ||
                     !string.IsNullOrEmpty(r.Data.Vejnavn) ||
                     !string.IsNullOrEmpty(r.Data.Husnr)));

                if (!hasValidAddressData)
                {
                    Console.WriteLine("[DAR] Address type but no valid address data found, returning null");
                    return null;
                }

                var addressResults = results.Select(r => new
                {
                    data = new
                    {
                        id = r.Data?.DARid,
                        displayLabel = r.Tekst,
                        vejnavn = r.Data?.Vejnavn,
                        husnr = r.Data?.Husnr,
                        postnr = r.Data?.Postnr,
                        postnrnavn = r.Data?.By,
                        lat = r.Data?.Lat ?? 0,
                        lon = r.Data?.Lon ?? 0
                    },
                    tekst = r.Tekst,
                    type = r.Type
                }).ToList();

              //  var jsonOutput = JsonSerializer.Serialize(addressResults, new JsonSerializerOptions { WriteIndented = true });
              //  Console.WriteLine($"[DAR] Found {results.Count} address results:\n{jsonOutput}");
                return addressResults;
            }
            
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"[DAR] HTTP request failed: {ex.Message}");
            return new { error = $"Error fetching DAR locations: {ex.Message}" };
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"[DAR] JSON parsing failed: {ex.Message}");
            return new { error = $"Error parsing DAR response: {ex.Message}" };
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DAR] Unexpected error: {ex.Message}");
            return new { error = $"Unexpected error: {ex.Message}" };
        }
    }
    
    [McpServerTool(Name = "get_spell_correction"), Description("Get spelling correction for Danish address queries")]
    public async Task<string> GetSpellingCorrectionsAsync(
        [Description("Query text to check for spelling corrections (e.g., 'Koopen' -> 'København')")] string query,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return string.Empty;

        // If Azure OpenAI is not configured, return original query
        if (_chatClient == null)
        {
            Console.WriteLine("[Spell] Azure OpenAI not configured, returning original query");
            return query;
        }

        try
        {
            string prompt = $@"
            You are a Danish language assistant that corrects address spelling errors.

            Rules:
            - Suggest corrections only if input seems misspelled.
            - Do NOT invent places.
            - Do NOT add new words.
            - Return only corrected text or original input.
            - Prefer Denmark geographic spellings.

            Example:
            User input: Aarhes → Aarhus
            User input: coobenhan → København
            User input: balance → balancen

            User input: {query}
            ";

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage("You are a helpful assistant that corrects Denmark address spellings."),
                new UserChatMessage(prompt)
            };

            // Call Azure OpenAI Chat model
            var completion = await _chatClient.CompleteChatAsync(messages, cancellationToken: ct);

            var responseText = completion.Value.Content[0].Text.Trim();

            // The model might add punctuation or quotes; clean it up.
            responseText = responseText
                .Trim('"', '\'', '.', ' ')
                .Replace("\n", "")
                .Replace("\r", "");

            // If nothing meaningful returned, keep original query
            if (string.IsNullOrWhiteSpace(responseText))
                return query;
            Console.WriteLine($"[Spell] Correction for '{query}': {responseText}");
            return responseText;
        }
        catch (TaskCanceledException)
        {
            Console.WriteLine($"[Spell] Suggestion canceled for query '{query}'");
            return query;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Spell] Error: {ex.Message}");
            return query; // Fallback to original query on error
        }
    }

    [McpServerTool(Name = "get_spell_suggestions"), Description("Get spelling suggestions for Danish address queries")]
    public async Task<string> GetSpellingSuggestionsAsync(
        [Description("Query text to check for spelling corrections (e.g., 'Koopen' -> 'København')")] string query,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return string.Empty;

        // If Azure OpenAI is not configured, return original query
        if (_chatClient == null)
        {
            Console.WriteLine("[Spell] Azure OpenAI not configured, returning original query");
            return query;
        }

        try
        {
            string prompt = $@"
You are a Danish language assistant that suggests address spellings.

Rules:
- Suggest places only if input seems matches query characters.
- Do NOT invent places.
- Do NOT add new words.
- Return only suggested denmark place or original input.
- Prefer Denmark geographic spellings.
- DO NOT include numeric characters in result.

Example:
User input: Aar → Aarhus
User input: Koopen → København
User input: balan → balancen
User input: rosen 456 → rosen
User input: {query}
";

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage("You are a helpful assistant that suggests Denmark address spellings."),
                new UserChatMessage(prompt)
            };

            // Call Azure OpenAI Chat model
            var completion = await _chatClient.CompleteChatAsync(messages, cancellationToken: ct);

            var responseText = completion.Value.Content[0].Text.Trim();

            // The model might add punctuation or quotes; clean it up.
            responseText = responseText
                .Trim('"', '\'', '.', ' ')
                .Replace("\n", "")
                .Replace("\r", "");

            // If nothing meaningful returned, keep original query
            if (string.IsNullOrWhiteSpace(responseText))
                return query;
            Console.WriteLine($"[Spell] Suggestion for '{query}': {responseText}");
            return responseText;
        }
        catch (TaskCanceledException)
        {
            Console.WriteLine($"[Spell] Suggestion canceled for query '{query}'");
            return query;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Spell] Error: {ex.Message}");
            return query; // Fallback to original query on error
        }
    }
}
