namespace AiDarSearchApi.Models;

public record SuggestionDto
{
    public string Id { get; set; }
    public string DisplayLabel { get; set; }
    public string Vejnavn { get; set; }
    public string Housenr { get; set; }
    public string Postnr { get; set; }
    public string City { get; set; }
    public double? Lat { get; set; }
    public double? Lon { get; set; }
    public double Score { get; set; }
    public string Source { get; set; }
    public List<string> Reasons { get; set; } = new();

    public SuggestionDto() { }
   
    public SuggestionDto(DarCandidate candidate)
    {
        if (candidate?.Data == null)
            return;

        Vejnavn = candidate.Data.Vejnavn;
        Housenr = candidate.Data.Husnr;
        Postnr = candidate.Data.Postnr;
        City = candidate.Data.By;
        DisplayLabel = $"{candidate.Data.Vejnavn} {candidate.Data.Husnr}, {candidate.Data.Postnr} {candidate.Data.By}";
        Id = candidate.Data.DARid;
        Lat = candidate.Data.Lat;
        Lon = candidate.Data.Lon;
        Score = 0;
        Source = "DAR";
    }

}
