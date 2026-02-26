namespace ConsoleApp1.Models;

public class Invite
{
    public int Id { get; set; }
    public string Code { get; set; } = Guid.NewGuid().ToString("N");
    public bool Used { get; set; }
    public string? UsedByUserId { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string CreatedByAdminId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
