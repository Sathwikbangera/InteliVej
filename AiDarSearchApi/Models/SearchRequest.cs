namespace AiDarSearchApi.Models;

public record SearchRequest
{
    public string Query { get; set; }
    public int CaretPos { get; set; }
    public UserLocation UserLocation { get; set; }
    public string UserId { get; set; }
    public bool BusinessContext { get; set; }
}
