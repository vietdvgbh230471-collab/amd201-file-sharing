namespace FileSharing.Api.Services;

public static class FileValidator
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB theo yêu cầu đề bài

    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".sh", ".msi", ".vbs", ".ps1", ".scr", ".com", ".pif", ".dll"
    };

    // Chữ ký Magic Bytes của các định dạng thực thi nguy hiểm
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
            return (false, "Vui lòng chọn file hợp lệ để tải lên.");

        if (file.Length > MaxFileSizeBytes)
            return (false, "Dung lượng file vượt quá giới hạn cho phép (tối đa 10MB).");

        var extension = Path.GetExtension(file.FileName);
        if (!string.IsNullOrEmpty(extension) && BlockedExtensions.Contains(extension))
            return (false, $"Định dạng file '{extension}' không được phép tải lên vì lý do bảo mật.");

        if (string.IsNullOrWhiteSpace(file.ContentType))
            return (false, "Không xác định được MIME type của file.");

        // Đọc 8 byte đầu tiên (Magic Bytes) để kiểm tra bản chất thật của file
        var headerBytes = new byte[8];
        using var stream = file.OpenReadStream();
        var bytesRead = await stream.ReadAsync(headerBytes.AsMemory(0, headerBytes.Length));

        foreach (var signature in DangerousMagicBytes)
        {
            if (bytesRead >= signature.Length && headerBytes.Take(signature.Length).SequenceEqual(signature))
            {
                return (false, "Phát hiện nội dung file thực thi không an toàn (Magic Bytes không hợp lệ).");
            }
        }

        return (true, string.Empty);
    }
}