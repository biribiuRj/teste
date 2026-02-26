using Microsoft.AspNetCore.Identity;

namespace ConsoleApp1.Models;

public class ApplicationUser : IdentityUser
{
    public string ApiKey { get; set; } = Guid.NewGuid().ToString("N");
    public bool IsAdmin { get; set; }
    public bool IsBanned { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}
