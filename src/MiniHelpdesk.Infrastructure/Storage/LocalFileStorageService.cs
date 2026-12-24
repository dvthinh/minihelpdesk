using Microsoft.Extensions.Configuration;
using MiniHelpdesk.Application.Interfaces;

namespace MiniHelpdesk.Infrastructure.Storage;

public class LocalFileStorageService : IFileStorageService
{
    private readonly string _rootPath;

    public LocalFileStorageService(IConfiguration configuration)
    {
        var configured = configuration["Attachments:StoragePath"];
        _rootPath = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(AppContext.BaseDirectory, "App_Data", "uploads")
            : Path.GetFullPath(configured);

        Directory.CreateDirectory(_rootPath);
    }

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken = default)
    {
        var safeExt = new string(extension.Where(c => char.IsLetterOrDigit(c) || c == '.').ToArray()).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(safeExt) || !safeExt.StartsWith('.'))
        {
            safeExt = ".bin";
        }

        var storedFileName = $"{Guid.NewGuid():N}{safeExt}";
        var destinationPath = ResolveSafePath(storedFileName);

        await using var fileStream = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(fileStream, cancellationToken);
        return storedFileName;
    }

    public Task<Stream?> OpenReadAsync(string storedFileName, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveSafePath(storedFileName);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string storedFileName, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveSafePath(storedFileName);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    private string ResolveSafePath(string storedFileName)
    {
        var fileOnly = Path.GetFileName(storedFileName);
        if (string.IsNullOrWhiteSpace(fileOnly) || !string.Equals(fileOnly, storedFileName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invalid storage file identifier.");
        }

        var combined = Path.GetFullPath(Path.Combine(_rootPath, fileOnly));
        if (!combined.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Storage path traversal attempt blocked.");
        }

        return combined;
    }
}
