namespace FileSharing.Api.Services;

public static class FileValidator
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;

    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".sh", ".msi", ".vbs", ".ps1", ".scr", ".com", ".pif", ".dll"
    };

    private static readonly byte[][] DangerousMagicBytes =
    [
        [0x4D, 0x5A],             // Windows Executable (.exe, .dll, .scr - "MZ")
        [0x7F, 0x45, 0x4C, 0x46], // Linux Executable (ELF)
        [0xCA, 0xFE, 0xBA, 0xBE], // macOS Universal Binary / Java Class
        [0xFE, 0xED, 0xFA, 0xCE], // macOS Mach-O (32-bit)
        [0xFE, 0xED, 0xFA, 0xCF], // macOS Mach-O (64-bit)
        [0x23, 0x21]              // Shell/Script Shebang ("#!")
    ];

    public static async Task<(bool IsValid, string ErrorMessage)> ValidateAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0)
            return (false, "Please select a valid file to upload.");

        if (file.Length > MaxFileSizeBytes)
            return (false, "The file size has exceeded the allowed limit (maximum 10MB).");

        var extension = Path.GetExtension(file.FileName);
        if (!string.IsNullOrEmpty(extension) && BlockedExtensions.Contains(extension))
            return (false, $"File format '{extension}' is not allowed to be uploaded for security reasons.");

        if (string.IsNullOrWhiteSpace(file.ContentType))
            return (false, "The file's MIME type is unknown.");

        var headerBytes = new byte[8];
        using var stream = file.OpenReadStream();
        var bytesRead = await stream.ReadAsync(headerBytes.AsMemory(0, headerBytes.Length));

        foreach (var signature in DangerousMagicBytes)
        {
            if (bytesRead >= signature.Length && headerBytes.Take(signature.Length).SequenceEqual(signature))
            {
                return (false, "Insecure executable file content detected.");
            }
        }

        return (true, string.Empty);
    }
}