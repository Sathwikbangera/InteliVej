using AiDarSearchApi.Models;

namespace AiDarSearchApi.Services;

public static class ResultReranker
{
    public static List<DarResponseItem> Rerank(IEnumerable<DarResponseItem> items, string originalQuery)
    {
        var q = originalQuery.Trim().ToLowerInvariant();
        return items
            .OrderByDescending(item => Score(item.Tekst?.ToLowerInvariant() ?? string.Empty, q))
            .ToList();
    }

    private static double Score(string resultText, string query)
    {
        if (string.IsNullOrEmpty(query)) return 0;
        if (resultText.StartsWith(query)) return 3.0;
        if (resultText.Contains(query))   return 2.0;
        return CharOverlapRatio(query, resultText);
    }

    private static double CharOverlapRatio(string query, string resultText)
    {
        if (string.IsNullOrEmpty(query)) return 0;
        var resultChars = new HashSet<char>(resultText);
        int matches = query.Count(c => resultChars.Contains(c));
        return (double)matches / query.Length;
    }
}
