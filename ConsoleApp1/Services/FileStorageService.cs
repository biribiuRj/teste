using System.Security.Cryptography;
using ConsoleApp1.Models;

namespace ConsoleApp1.Services;

public class FileStorageService(AppOptions options)
{
    public async Task<(string StoredPath, string Sha256)> SaveAsync(IFormFile file, string hash, CancellationToken ct)
    {
        Directory.CreateDirectory(options.FilesDirectory);
        var path = System.IO.Path.Combine(options.FilesDirectory, hash);

        await using var output = File.Create(path);
        using var sha = SHA256.Create();
        await using var crypto = new CryptoStream(output, sha, CryptoStreamMode.Write);
        await file.CopyToAsync(crypto, ct);
        await crypto.FlushAsync(ct);
        return (path, Convert.ToHexString(sha.Hash ?? []));
    }

    public void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public static string NewHash() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(9))
        .Replace("+", "-").Replace("/", "_").TrimEnd('=');
}
