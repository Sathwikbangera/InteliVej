using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using AiDarSearchApi.Models;

namespace AiDarSearchApi.Services;

public class DarClient : IDarClient
{
    private readonly HttpClient _http;

    public DarClient(HttpClient http) => _http = http;

   
    public async Task<List<DarCandidate>> AutocompleteAsync(string query, string postnr = null, CancellationToken ct = default)
    {
        try
        {
            var url = $"https://api.dataforsyningen.dk/autocomplete?q={Uri.EscapeDataString(query)}%{postnr}&fuzzy=true&per_side=20";
            Console.WriteLine($"[DAR] Fetching URL: {url}");

            var response = await _http.GetStringAsync(url, ct);

            var results = JsonSerializer.Deserialize<List<DarCandidate>>(response, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return results ?? new List<DarCandidate>();
        }
        catch (TaskCanceledException)
        {
              Console.WriteLine($"DAR failled");
            return null;
        }
    }

    public async Task<List<DarCandidate>> AutoFindStreetName(string query, string postnr = null, CancellationToken ct = default)
    {
        var url = $"https://api.dataforsyningen.dk/autocomplete?q={Uri.EscapeDataString(query)}&fuzzy=true&per_side=20";
        Console.WriteLine($"[DAR] Fetching URL: {url}");

        var response = await _http.GetStringAsync(url, ct);

        var results = JsonSerializer.Deserialize<List<DarCandidate>>(response, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return results ?? new List<DarCandidate>();
    }

}
