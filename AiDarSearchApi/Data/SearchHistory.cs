namespace AiDarSearchApi.Data;

public class SearchHistory
{
    public int Id { get; set; }
    public string UserId { get; set; }
    public string Query { get; set; }
    public string SelectedAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
