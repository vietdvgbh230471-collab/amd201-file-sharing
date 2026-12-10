using System.ComponentModel.DataAnnotations;

namespace FileSharing.Api.Models;

public class FileRecord
{
	[Key]
	public Guid Id { get; set; } = Guid.NewGuid();

	[Required]
	[MaxLength(12)]
	public string Code { get; set; } = string.Empty;

	[Required]
	[MaxLength(255)]
	public string OriginalFilename { get; set; } = string.Empty;

	[Required]
	[MaxLength(100)]
	public string MimeType { get; set; } = string.Empty;

	public long SizeBytes { get; set; }

	[Required]
	public string StoragePath { get; set; } = string.Empty;

	public int? MaxDownloads { get; set; }

	public int DownloadCount { get; set; } = 0;

	public DateTime? ExpiresAt { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string? PasswordHash { get; set; }
}