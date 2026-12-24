using MiniHelpdesk.Domain.Exceptions;

namespace MiniHelpdesk.Domain.Rules;

public static class AttachmentValidationRules
{
    public const long DefaultMaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly Dictionary<string, string[]> AllowedExtensionsAndMimes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = ["image/png"],
        [".jpg"] = ["image/jpeg"],
        [".jpeg"] = ["image/jpeg"],
        [".gif"] = ["image/gif"],
        [".webp"] = ["image/webp"],
        [".pdf"] = ["application/pdf"],
        [".txt"] = ["text/plain"],
        [".log"] = ["text/plain", "application/octet-stream"],
        [".csv"] = ["text/csv", "text/plain", "application/vnd.ms-excel"],
        [".doc"] = ["application/msword"],
        [".docx"] = ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"],
        [".xls"] = ["application/vnd.ms-excel"],
        [".xlsx"] = ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"],
        [".zip"] = ["application/zip", "application/x-zip-compressed"]
    };

    public static string SanitizeFileName(string? rawFileName)
    {
        if (string.IsNullOrWhiteSpace(rawFileName))
        {
            throw new ValidationException("file", "File name is required.");
        }

        var fileName = Path.GetFileName(rawFileName.Trim());
        var invalidChars = Path.GetInvalidFileNameChars();
        var cleaned = new string(fileName.Where(c => !invalidChars.Contains(c) && !char.IsControl(c)).ToArray()).Trim();

        if (string.IsNullOrWhiteSpace(cleaned) || cleaned.Length > 255)
        {
            throw new ValidationException("file", "File name is invalid or exceeds 255 characters.");
        }

        return cleaned;
    }

    public static void ValidateMetadataAndSignature(
        string fileName,
        string? contentType,
        long fileSizeBytes,
        ReadOnlySpan<byte> headerBytes,
        long maxFileSizeBytes = DefaultMaxFileSizeBytes)
    {
        if (fileSizeBytes <= 0)
        {
            throw new ValidationException("file", "Uploaded file cannot be empty.");
        }

        if (fileSizeBytes > maxFileSizeBytes)
        {
            var maxMb = Math.Round(maxFileSizeBytes / (1024.0 * 1024.0), 1);
            throw new ValidationException("file", $"File size exceeds the maximum allowed limit of {maxMb} MB.");
        }

        var extension = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensionsAndMimes.TryGetValue(extension, out var allowedMimes))
        {
            throw new ValidationException("file", $"File extension '{extension}' is not allowed.");
        }

        var normalizedMime = (contentType ?? string.Empty).Split(';')[0].Trim();
        if (string.IsNullOrWhiteSpace(normalizedMime) ||
            !allowedMimes.Any(m => string.Equals(m, normalizedMime, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ValidationException("file", $"Content type '{normalizedMime}' is not allowed for '{extension}' files.");
        }

        if (!MatchesExpectedMagicBytes(extension, headerBytes))
        {
            throw new ValidationException("file", $"File contents do not match the expected signature for '{extension}'.");
        }
    }

    private static bool MatchesExpectedMagicBytes(string extension, ReadOnlySpan<byte> header)
    {
        switch (extension.ToLowerInvariant())
        {
            case ".png":
                return header.Length >= 8 &&
                       header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                       header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;

            case ".jpg":
            case ".jpeg":
                return header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

            case ".gif":
                return header.Length >= 4 &&
                       header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38;

            case ".webp":
                return header.Length >= 12 &&
                       header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                       header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;

            case ".pdf":
                return header.Length >= 4 &&
                       header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46; // %PDF

            case ".zip":
            case ".docx":
            case ".xlsx":
                return header.Length >= 4 &&
                       header[0] == 0x50 && header[1] == 0x4B &&
                       (header[2] == 0x03 || header[2] == 0x05 || header[2] == 0x07);

            case ".doc":
            case ".xls":
                return header.Length >= 8 &&
                       header[0] == 0xD0 && header[1] == 0xCF && header[2] == 0x11 && header[3] == 0xE0;

            case ".txt":
            case ".log":
            case ".csv":
                // Reject null bytes typical of disguised binary executables
                return !header.Contains((byte)0x00);

            default:
                return false;
        }
    }
}
