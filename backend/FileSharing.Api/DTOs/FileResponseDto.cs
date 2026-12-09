namespace FileSharing.Api.DTOs;

public record FileResponseDto(
    string Code,
    string OriginalFilename,
    string MimeType,
    long SizeBytes,
    int? MaxDownloads,
    int DownloadCount,
    DateTime? ExpiresAt,
    DateTime CreatedAt
);