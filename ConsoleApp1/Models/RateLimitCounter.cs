namespace ConsoleApp1.Models;

public class RateLimitCounter
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public int Count { get; set; }
    public DateTime WindowStart { get; set; }
    public DateTime? BlockedUntil { get; set; }
}
