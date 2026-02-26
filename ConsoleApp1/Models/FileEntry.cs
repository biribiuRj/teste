namespace ConsoleApp1.Models;

public class FileEntry
{
    public int Id { get; set; }
    public string OwnerUserId { get; set; } = string.Empty;
    public string Hash { get; set; } = string.Empty;
    public string OriginalFilename { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string ContentType { get; set; } = "application/octet-stream";
    public int DownloadLimit { get; set; } = 5;
    public int TimesDownloaded { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? LastDownloadAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool Deleted { get; set; }
    public string Sha256 { get; set; } = string.Empty;
}
