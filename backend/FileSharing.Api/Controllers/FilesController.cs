using System.Security.Cryptography;
using FileSharing.Api.Data;
using FileSharing.Api.DTOs;
using FileSharing.Api.Models;
using FileSharing.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FileSharing.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FilesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IStorageService _storage;

    public FilesController(AppDbContext db, IStorageService storage)
    {
        _db = db;
        _storage = storage;
    }

    [HttpPost("upload")]
    [RequestSizeLimit(50 * 1024 * 1024)] // Giới hạn 50MB
    public async Task<ActionResult<FileResponseDto>> Upload(
        IFormFile file,
        [FromForm] int? maxDownloads,
        [FromForm] int? expiresInMinutes)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { message = "Vui lòng chọn file hợp lệ." });

        var storagePath = await _storage.SaveFileAsync(file);
        var code = GenerateShortCode(6);

        var record = new FileRecord
        {
            Code = code,
            OriginalFilename = file.FileName,
            MimeType = file.ContentType,
            SizeBytes = file.Length,
            StoragePath = storagePath,
            MaxDownloads = maxDownloads,
            ExpiresAt = expiresInMinutes.HasValue
                ? DateTime.UtcNow.AddMinutes(expiresInMinutes.Value)
                : null
        };

        _db.Files.Add(record);
        await _db.SaveChangesAsync();

        return Ok(MapToDto(record));
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<FileResponseDto>> GetMetadata(string code)
    {
        var record = await _db.Files.FirstOrDefaultAsync(f => f.Code == code);
        if (record == null)
            return NotFound(new { message = "Không tìm thấy file." });

        if (IsExpired(record))
            return StatusCode(StatusCodes.Status410Gone, new { message = "Link chia sẻ đã hết hạn hoặc hết lượt tải." });

        return Ok(MapToDto(record));
    }

    [HttpGet("{code}/download")]
    public async Task<IActionResult> Download(string code)
    {
        var record = await _db.Files.FirstOrDefaultAsync(f => f.Code == code);
        if (record == null)
            return NotFound(new { message = "Không tìm thấy file." });

        if (IsExpired(record))
            return StatusCode(StatusCodes.Status410Gone, new { message = "Link chia sẻ đã hết hạn hoặc hết lượt tải." });

        var stream = await _storage.GetFileStreamAsync(record.StoragePath);
        if (stream == null)
            return NotFound(new { message = "File vật lý không còn tồn tại." });

        record.DownloadCount++;
        await _db.SaveChangesAsync();

        return File(stream, record.MimeType, record.OriginalFilename);
    }

    private static bool IsExpired(FileRecord record)
    {
        if (record.ExpiresAt.HasValue && DateTime.UtcNow > record.ExpiresAt.Value)
            return true;
        if (record.MaxDownloads.HasValue && record.DownloadCount >= record.MaxDownloads.Value)
            return true;
        return false;
    }

    private static string GenerateShortCode(int length)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
        return RandomNumberGenerator.GetString(chars, length);
    }

    private static FileResponseDto MapToDto(FileRecord r) =>
        new(r.Code, r.OriginalFilename, r.MimeType, r.SizeBytes, r.MaxDownloads, r.DownloadCount, r.ExpiresAt, r.CreatedAt);

    [HttpDelete("{code}")]
    public async Task<IActionResult> Delete(string code)
    {
        var record = await _db.Files.FirstOrDefaultAsync(f => f.Code == code);
        if (record == null)
            return NotFound(new { message = "Không tìm thấy file hoặc file đã bị xóa." });

        // 1. Xóa file vật lý trong thư mục Uploads (hoặc Cloud Storage sau này)
        _storage.DeleteFile(record.StoragePath);

        // 2. Xóa thông tin file khỏi Database
        _db.Files.Remove(record);
        await _db.SaveChangesAsync();

        return NoContent(); // Trả về mã 204 No Content chuẩn REST API
    }
}