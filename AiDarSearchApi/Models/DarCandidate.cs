using System.Text.Json.Serialization;

namespace AiDarSearchApi.Models;

public class DarCandidate
{
    [JsonPropertyName("data")]
    public DarData Data { get; set; }
}

public class DarData
{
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
}
