using System.Runtime.ConstrainedExecution;
using System.Text.Json;
using AiDarSearchApi.Models;
using AiDarSearchApi.Services;
using Microsoft.AspNetCore.Mvc;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace AiDarSearchApi.Controllers;

[ApiController]
[Route("api/ai-dar")]
public class AiDarController : ControllerBase
{
    private readonly ILLMService _llm;
    private readonly IDarClient _dar;
    private readonly IReranker _reranker;

    public AiDarController(ILLMService llm, IDarClient dar, IReranker reranker)
    {
        _llm = llm;
        _dar = dar;
        _reranker = reranker;
    }

    [HttpPost("search1")] //30-10-2025 version 1.0.0
    public async Task<IActionResult> Search1([FromBody] SearchRequest req, CancellationToken ct)
    {

        // 1️ AI parsing
        Console.WriteLine("===== API triggered word ====="+req.Query+" ==");
        var parseResult = await _llm.ParseQueryAsync(req.Query, req.CaretPos, req.UserLocation, ct);
        Console.WriteLine("===== [1] AI Parsing Output =====");
        Console.WriteLine(JsonSerializer.Serialize(parseResult, new JsonSerializerOptions { WriteIndented = true }));

        // 2️ DAR autocomplete
        var darResults = await _dar.AutocompleteAsync(parseResult.CorrectedQuery, req.UserLocation?.Postnr, ct);
        Console.WriteLine("===== [2] DAR Autocomplete Output =====");
        //Console.WriteLine(JsonSerializer.Serialize(darResults, new JsonSerializerOptions { WriteIndented = true }));

        //Fall back spell correction
        if (darResults == null || darResults.Count == 0)
        {

            var suggestion = await _llm.GetSpellingSuggestionAsync(req.Query, ct);
            Console.WriteLine($"[AI Fallback] Did you mean: {suggestion}?");

            // Try again with corrected query
            darResults = await _dar.AutocompleteAsync(suggestion, req.UserLocation?.Postnr, ct);
        }

        // 3️ Convert to SuggestionDto
        // var candidates = darResults.Select(x => new SuggestionDto(x)).ToList();
        var candidates = darResults
                 .Select(x => x.ToDto())
                 .Where(x => x != null)
                 .ToList();

        Console.WriteLine("===== [3] Candidates (SuggestionDto) =====");
       // Console.WriteLine(JsonSerializer.Serialize(candidates, new JsonSerializerOptions { WriteIndented = true }));

        // 4️s Rerank results
        var ranked = await _reranker.RerankAsync(req, candidates, parseResult, ct);
        Console.WriteLine("===== [4] Reranked Results =====");
        //Console.WriteLine(JsonSerializer.Serialize(ranked, new JsonSerializerOptions { WriteIndented = true }));


        // 5. Return top suggestions
        return Ok(new { suggestions = ranked.Take(8), debug = new { parse = parseResult, totalCandidates = candidates.Count } });
    }

    [HttpPost("search")] //version 2.0.0
    public async Task<IActionResult> Search([FromBody] SearchRequest req, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(req.Query))
        {
            return Ok();
        }
        bool isPostnr = true;
        if (!req.Query.Any(char.IsDigit)) // ✅ if query does NOT contain a number
        {
            isPostnr = false;
        }
        try
        {
            var postnr = isPostnr ? req.UserLocation?.Postnr : "1";

            Console.WriteLine("===== API triggered word =====" + req.Query + " == " + ct + "==");
            var darResults = await _dar.AutocompleteAsync(req.Query, postnr, ct);

            //Fall back spell correction
            if (darResults == null || darResults.Count == 0)
            {
                try { 
                var suggestion = await _llm.GetSpellingSuggestionAsync(req.Query, ct);
                Console.WriteLine($"[AI Fallback] Did you mean: {suggestion}?");

                // Try again with corrected query
                darResults = await _dar.AutocompleteAsync(suggestion, req.UserLocation?.Postnr, ct);
                var candi = darResults
                     .Select(x => x.ToDto())
                     .Where(x => x != null)
                     .ToList();

                Console.WriteLine("===== [3] Candidates (SuggestionDto) =====");

                var cor = await _llm.GetSpellingSuggestionAsync(req.Query, ct);
                Console.WriteLine($"[AI Fallback] Did you mean: {cor}?");

                var autof = await _llm.GetAutofill(req.Query, ct);
                Console.WriteLine($"[AI Fallback] Auto suggestions {autof}?");

                var sugg = await _llm.GetSuggestions(req.Query, ct);
                Console.WriteLine($"[AI Fallback] Auto suggestions {sugg}?");

                    // 5. Return top suggestions
                    return Ok(new { suggestions = candi, debug = new { parse = cor, fill = autof, sug = sugg, totalCandidates = candi.Count } });
                }
                catch (TaskCanceledException)
                {
                    //  Console.WriteLine($"Autocomplete canceled for query '{query}' — likely superseded by new input.");
                    return Ok();
                }
            }
            // 3️ Convert to SuggestionDto
            // var candidates = darResults.Select(x => new SuggestionDto(x)).ToList();
            var candidates = darResults
                     .Select(x => x.ToDto())
                     .Where(x => x != null)
                     .ToList();

            Console.WriteLine("===== [3] Candidates (SuggestionDto) =====");

            var correction = await _llm.GetSpellingSuggestionAsync(req.Query, ct);
            Console.WriteLine($"[AI Fallback] Did you mean: {correction}?");

            var autofill = await _llm.GetAutofill(req.Query, ct);
            Console.WriteLine($"[AI Fallback] Auto suggestions {autofill}?");
            var sugges = await _llm.GetSuggestions(req.Query, ct);
            Console.WriteLine($"[AI Fallback] Auto suggestions: {string.Join(", ", sugges)}");
            // 5. Return top suggestions
            return Ok(new { suggestions = candidates, debug = new { parse = correction, fill = autofill, sug = sugges, totalCandidates = candidates.Count } });
        }
        catch (TaskCanceledException)
        {
            //  Console.WriteLine($"Autocomplete canceled for query '{query}' — likely superseded by new input.");
            return Ok();
        }
    }

    [HttpPost("AskAi")]
    public async Task<IActionResult> AskAi([FromBody] string value, CancellationToken ct)
    {

        // 1️ AI parsing
        Console.WriteLine("===== API triggered word =====" + value + " ==");
        var result = await _llm.GetChatReply(value, ct);
        Console.WriteLine("=====Chat output =====" + result +"=====");


        // 5. Return top suggestions
        return Ok(result);
    }
}
