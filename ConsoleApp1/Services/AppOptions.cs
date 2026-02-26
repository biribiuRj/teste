namespace ConsoleApp1.Services;

public class AppOptions
{
    public string BaseUrl { get; set; } = "http://localhost:8080";
    public bool StrictSecurity { get; set; } = false;
    public bool AllowInitialSetup { get; set; } = true;
    public string FilesDirectory { get; set; } = "/var/lib/frankmega/files";
    public int MaxUploadMb { get; set; } = 100;
    public int DefaultDownloadLimit { get; set; } = 5;
    public int MaxExpiryHours { get; set; } = 24;
}
