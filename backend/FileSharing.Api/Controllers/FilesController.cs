using System.Collections.Concurrent;
using System.Security.Cryptography;
using FileSharing.Api.Data;
using FileSharing.Api.DTOs;
using FileSharing.Api.Models;
using FileSharing.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FileSharing.Api.Controllers;

[ApiController]
[Route("files")]
public class FilesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IStorageService _storage;

    // Khóa đồng bộ theo từng mã file để chống vượt quá maxDownloads khi nhiều người tải đồng thời
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> FileLocks = new(StringComparer.OrdinalIgnoreCase);

    public FilesController(AppDbContext db, IStorageService storage)
    {
        _db = db;
        _storage = storage;
    }

    // 1. POST /files - Upload file (hỗ trợ đặt mật khẩu BCrypt)
    [HttpPost]
    [RequestSizeLimit(FileValidator.MaxFileSizeBytes)]
    public async Task<ActionResult<FileResponseDto>> Upload(
        IFormFile file,
        [FromForm] int? maxDownloads,
        [FromForm] int? expiresInMinutes,
        [FromForm] string? password,
        CancellationToken cancellationToken = default)
    {
        var (isValid, errorMessage) = await FileValidator.ValidateAsync(file);
        if (!isValid)
            return BadRequest(new { message = errorMessage });

        var storagePath = await _storage.SaveFileAsync(file, cancellationToken);
        var code = await GenerateUniqueCodeAsync(cancellationToken);

        var record = new FileRecord
        {
            Code = code,
            OriginalFilename = Path.GetFileName(file.FileName),
            MimeType = file.ContentType,
            SizeBytes = file.Length,
            StoragePath = storagePath,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresInMinutes.HasValue && expiresInMinutes.Value > 0
                ? DateTime.UtcNow.AddMinutes(expiresInMinutes.Value)
                : null,
            MaxDownloads = maxDownloads.HasValue && maxDownloads.Value > 0
                ? maxDownloads.Value
                : null,
            PasswordHash = !string.IsNullOrWhiteSpace(password)
                ? BCrypt.Net.BCrypt.HashPassword(password)
                : null
        };

        _db.Files.Add(record);
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(MapToDto(record));
    }

    // 2. GET /files/{code}/info - Xem thông tin metadata của file
    [HttpGet("{code}/info")]
    public async Task<ActionResult<FileResponseDto>> GetMetadata(string code)
    {
        var record = await _db.Files.FirstOrDefaultAsync(f => f.Code == code.ToUpper());
        if (record == null)
            return NotFound(new { message = "Không tìm thấy file." });

        if (IsExpiredOrLimitReached(record))
            return StatusCode(StatusCodes.Status410Gone, new { message = "File đã hết hạn hoặc đã đạt giới hạn lượt tải." });

        return Ok(MapToDto(record));
    }

    // 3a. GET /files/{code} - Tải file không đặt mật khẩu
    [HttpGet("{code}")]
    public async Task<IActionResult> DownloadGet(string code)
    {
        return await ProcessDownloadAsync(code, providedPassword: null);
    }

    // 3b. POST /files/{code} - Tải file có mật khẩu bảo vệ
    [HttpPost("{code}")]
    public async Task<IActionResult> DownloadPost(string code, [FromBody] DownloadRequestDto? request)
    {
        return await ProcessDownloadAsync(code, request?.Password);
    }

    // 4. DELETE /files/{code} - Xóa file chủ động
    [HttpDelete("{code}")]
    public async Task<IActionResult> Delete(string code)
    {
        var normalizedCode = code.ToUpper();
        var record = await _db.Files.FirstOrDefaultAsync(f => f.Code == normalizedCode);
        if (record == null)
            return NotFound(new { message = "Không tìm thấy file để xóa." });

        _storage.DeleteFile(record.StoragePath);
        _db.Files.Remove(record);
        await _db.SaveChangesAsync();
        FileLocks.TryRemove(normalizedCode, out _);

        return NoContent();
    }

    private async Task<IActionResult> ProcessDownloadAsync(string code, string? providedPassword)
    {
        var normalizedCode = code.ToUpper();
        var fileLock = FileLocks.GetOrAdd(normalizedCode, _ => new SemaphoreSlim(1, 1));

        await fileLock.WaitAsync();
        try
        {
            var record = await _db.Files.FirstOrDefaultAsync(f => f.Code == normalizedCode);
            if (record == null)
                return NotFound(new { message = "Không tìm thấy file." });

            if (IsExpiredOrLimitReached(record))
                return StatusCode(StatusCodes.Status410Gone, new { message = "File đã hết hạn hoặc đã đạt giới hạn lượt tải." });

            // Kiểm tra mật khẩu BCrypt nếu file được bảo vệ
            if (!string.IsNullOrEmpty(record.PasswordHash))
            {
                if (string.IsNullOrEmpty(providedPassword) || !BCrypt.Net.BCrypt.Verify(providedPassword, record.PasswordHash))
                {
                    return Unauthorized(new { message = "File được bảo vệ bằng mật khẩu. Vui lòng nhập đúng mật khẩu." });
                }
            }

            var stream = await _storage.GetFileStreamAsync(record.StoragePath);
            if (stream == null)
                return NotFound(new { message = "File vật lý không còn tồn tại trên máy chủ." });

            // Tăng lượt tải an toàn bên trong vùng khóa đồng bộ
            record.DownloadCount++;
            await _db.SaveChangesAsync();

            return File(stream, record.MimeType, record.OriginalFilename);
        }
        finally
        {
            fileLock.Release();
        }
    }

    private static bool IsExpiredOrLimitReached(FileRecord record)
    {
        if (record.ExpiresAt.HasValue && DateTime.UtcNow >= record.ExpiresAt.Value)
            return true;

        if (record.MaxDownloads.HasValue && record.DownloadCount >= record.MaxDownloads.Value)
            return true;

        return false;
    }

    private async Task<string> GenerateUniqueCodeAsync(CancellationToken cancellationToken)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        while (true)
        {
            var code = new string(Enumerable.Range(0, 6)
                .Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)])
                .ToArray());

            if (!await _db.Files.AnyAsync(f => f.Code == code, cancellationToken))
                return code;
        }
    }

    private static FileResponseDto MapToDto(FileRecord record) => new()
    {
        Code = record.Code,
        OriginalFilename = record.OriginalFilename,
        MimeType = record.MimeType,
        SizeBytes = record.SizeBytes,
        CreatedAt = record.CreatedAt,
        ExpiresAt = record.ExpiresAt,
        MaxDownloads = record.MaxDownloads,
        DownloadCount = record.DownloadCount,
        HasPassword = !string.IsNullOrEmpty(record.PasswordHash)
    };
}