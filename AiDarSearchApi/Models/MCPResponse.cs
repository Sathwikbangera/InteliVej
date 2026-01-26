namespace AiDarSearchApi.Models
{
    public class McpResponset
    {
        public McpResult result { get; set; }
        public int id { get; set; }
        public string jsonrpc { get; set; }
    }

    public class McpResult
    {
        public List<McpContent> content { get; set; }
    }

    public class McpContent
    {
        public string type { get; set; }
        public string text { get; set; }
    }

}
