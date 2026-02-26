namespace ConsoleApp1.Models;

public class SecurityEvent
{
    public int Id { get; set; }
    public string? UserId { get; set; }
    public string Ip { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
