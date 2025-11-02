namespace AiDarSearchApi.Models;

public record ParseResult
{
    public string CorrectedQuery { get; set; }
    public string Street { get; set; }
    public string Housenr { get; set; }
    public string Intent { get; set; }
}
