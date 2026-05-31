using System.Text.Json;
using System.Text.Json.Serialization;

namespace AiDarSearchApi.Models;

public class DarResponseItem
{
    [JsonPropertyName("tekst")] public string Tekst { get; set; } = string.Empty;
    [JsonPropertyName("type")]  public string Type  { get; set; } = string.Empty;
    [JsonPropertyName("data")]  public DarAddressData? Data { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public class DarAddressData
{
    [JsonPropertyName("id")]         public string? Id         { get; set; }
    [JsonPropertyName("vejnavn")]    public string? Vejnavn    { get; set; }
    [JsonPropertyName("husnr")]      public string? Husnr      { get; set; }
    [JsonPropertyName("postnr")]     public string? Postnr     { get; set; }
    [JsonPropertyName("postnrnavn")] public string? Postnrnavn { get; set; }
    [JsonPropertyName("lat")]        public double  Lat        { get; set; }
    [JsonPropertyName("lon")]        public double  Lon        { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}
