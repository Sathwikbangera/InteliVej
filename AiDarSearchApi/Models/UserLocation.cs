namespace AiDarSearchApi.Models;

public record UserLocation
{
    public string Postnr { get; set; }
    public string By { get; set; }
    public double? Lat { get; set; }
    public double? Lon { get; set; }
}
