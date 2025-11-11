using System.Text.Json;
using AiDarSearchApi.Models;
using Azure;
using Azure.AI.OpenAI;
using OpenAI.Chat;

namespace AiDarSearchApi.Services
{
    public class AzureOpenAIService : ILLMService
    {
        private readonly ChatClient _chatClient;

        public AzureOpenAIService(IConfiguration config)
        {
            // ✅ Read from appsettings.json
            var endpoint = new Uri(config["AzureOpenAI:Endpoint"] ?? throw new ArgumentNullException("Endpoint missing"));
            var apiKey = config["AzureOpenAI:ApiKey"] ?? throw new ArgumentNullException("API Key missing");
            var deploymentName = config["AzureOpenAI:Model"] ?? "gpt-4o-mini";

            // ✅ Create Azure client and chat client
            var azureClient = new AzureOpenAIClient(endpoint, new AzureKeyCredential(apiKey));
            _chatClient = azureClient.GetChatClient(deploymentName);
        }

        public async Task<ParseResult> ParseQueryAsync(string query, int caretPos, UserLocation userLocation, CancellationToken ct = default)
        {
            string prompt = $@"
                You are an API service that must output only valid JSON.
                Do not include any explanations or text before or after the JSON.

                Normalize and correct the Danish address. 
                Here User input is danish street name search word, if they are incomplete character correct with denmark country streetnames.
                
                User input: '{query}' 
                User location: {userLocation?.Postnr}, {userLocation?.By}

                Return strictly in JSON format:
                {{
                  ""correctedQuery"": ""..."",
                  ""street"": ""..."",
                  ""housenr"": ""..."",
                  ""intent"": ""address|landmark|partial""
                }}";


            var messages = new List<ChatMessage>
            {
                new SystemChatMessage("You are a helpful assistant."),
                new UserChatMessage(prompt)
            };

            // ✅ Latest syntax for SDK v2.0+
            var response = await _chatClient.CompleteChatAsync(messages, cancellationToken: ct);
           string responseText = response.Value.Content[0].Text.Trim();

            // ✅ Parse model output safely

            try
            {
                // Attempt to parse as JSON
            
                return JsonSerializer.Deserialize<ParseResult>(
                            responseText,
                            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                        ) ?? new ParseResult { CorrectedQuery = query };

            }
            catch (JsonException)
            {
                // Log the unexpected output for debugging
                Console.WriteLine("⚠️ Model returned non-JSON output:\n" + responseText);

                // Try extracting JSON substring if possible
                int start = responseText.IndexOf('{');
                int end = responseText.LastIndexOf('}');
                if (start >= 0 && end > start)
                {
                    string jsonPart = responseText.Substring(start, end - start + 1);
                    try
                    {
                        return JsonSerializer.Deserialize<ParseResult>(jsonPart)
                               ?? new ParseResult { CorrectedQuery = query };
                    }
                    catch
                    {
                        // Still invalid → fallback
                    }
                }

                // Final fallback
                return new ParseResult { CorrectedQuery = query };
            }

        }

        public async Task<string> GetSpellingSuggestionAsync(string query, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(query))
                return string.Empty;
            try
            {
                string prompt = $@"
                    You are a Danish language assistant that corrects address spelling errors.
                    Return only the corrected address if needed, otherwise return the same text.

                    Example:
                    User input: Aar → Aarhus
                    User input: Koopen → København
                    User input: balan → balancen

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

                return responseText;
            }
            catch (TaskCanceledException)
            {
                //  Console.WriteLine($"Suggestion canceled for query '{query}' — likely superseded by new input.");
                return query;
            }
        }
        public async Task<string> GetAutofill(string query, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(query))
                return string.Empty;
            try
            {
                string prompt = $@"
                    You are a Danish language assistant that autofills address spelling errors.
                    Return only the corrected address if needed, otherwise return the same text.

                    Example:
                    User input: a → Aarhus,
                    User input: k → København
                    User input: de → denmark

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

                return responseText;
            }
            catch (TaskCanceledException)
            {
              //  Console.WriteLine($"Autocomplete canceled for query '{query}' — likely superseded by new input.");
                return query;
            }
        }
        public async Task<List<string>> GetSuggestions(string query, CancellationToken ct = default)
        {
            var suggestions = new List<string>();

            if (string.IsNullOrWhiteSpace(query))
                return suggestions;

            try
            {
                string prompt = $@"
                    You are a Danish language assistant that provides possible address or place name suggestions based on partial or misspelled input.
                    Return **up to 5** short, relevant suggestions (only names, no explanations or extra text).
                    Respond as a plain list separated by commas.

                    Example:
                    User input: a → Aarhus, Aalborg, Aabenraa, Assens, Augustenborg
                    User input: ko → København, Korsør, Kolding, Kolind, Korup

                    User input: {query}
                    ";

                var messages = new List<ChatMessage>
        {
            new SystemChatMessage("You are a helpful assistant that suggests Danish addresses or place names."),
            new UserChatMessage(prompt)
        };

                var completion = await _chatClient.CompleteChatAsync(messages, cancellationToken: ct);

                var responseText = completion.Value.Content[0].Text.Trim();

                // Clean up and split suggestions
                responseText = responseText
                    .Trim('"', '\'', '.', ' ')
                    .Replace("\n", "")
                    .Replace("\r", "");

                // Split by comma or line if model returns list format
                suggestions = responseText
                    .Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct()
                    .Take(5)
                    .ToList();

                if (!suggestions.Any())
                    suggestions.Add(query); // fallback

                return suggestions;
            }
            catch (TaskCanceledException)
            {
                // Console.WriteLine($"Autocomplete canceled for query '{query}' — likely superseded by new input.");
                suggestions.Add(query);
                return suggestions;
            }
        }

        public async Task<string> GetChatReply(string query, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(query))
                return string.Empty;

            string prompt = $@"{query}";

            var messages = new List<ChatMessage>
            {
                new SystemChatMessage("You are a helpful assistant that replies for my chat"),
                new UserChatMessage(prompt)
            };



            // Call Azure OpenAI Chat model
            var completion = await _chatClient.CompleteChatAsync(messages, cancellationToken: ct);

            var responseText = completion.Value.Content[0].Text.Trim();

          
            // If nothing meaningful returned, keep original query
            if (string.IsNullOrWhiteSpace(responseText))
                return query;

            return responseText;
        }


    }
}
