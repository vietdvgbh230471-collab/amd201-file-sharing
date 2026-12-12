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

    private static readonly ConcurrentDictionary<string, SemaphoreSlim> FileLocks = new(StringComparer.OrdinalIgnoreCase);

    public FilesController(AppDbContext db, IStorageService storage)
    {
        _db = db;
        _storage = storage;
    }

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

    [HttpPost("multiple")]
    [RequestSizeLimit(55 * 1024 * 1024)]
    public async Task<ActionResult<List<FileResponseDto>>> UploadMultiple(
        [FromForm] List<IFormFile> files,
        [FromForm] int? maxDownloads,
        [FromForm] int? expiresInMinutes,
        [FromForm] string? password,
        CancellationToken cancellationToken = default)
    {
        if (files == null || files.Count == 0)
            return BadRequest(new { message = "Please select at least one file." });

        if (files.Count > 5)
            return BadRequest(new { message = "You can upload a maximum of 5 files at once." });

        foreach (var file in files)
        {
            var (isValid, errorMessage) =
                await FileValidator.ValidateAsync(file);

            if (!isValid)
                return BadRequest(new
                {
                    file = file.FileName,
                    message = errorMessage
                });
        }

        var results = new List<FileResponseDto>();

        foreach (var file in files)
        {
            var storagePath = await _storage.SaveFileAsync(
                file, cancellationToken);

            var code = await GenerateUniqueCodeAsync(cancellationToken);

            var record = new FileRecord
            {
                Code = code,
                OriginalFilename = Path.GetFileName(file.FileName),
                MimeType = file.ContentType,
                SizeBytes = file.Length,
                StoragePath = storagePath,
                CreatedAt = DateTime.UtcNow,

                ExpiresAt = expiresInMinutes.HasValue &&
                            expiresInMinutes.Value > 0
                    ? DateTime.UtcNow.AddMinutes(expiresInMinutes.Value)
                    : null,

                MaxDownloads = maxDownloads.HasValue &&
                               maxDownloads.Value > 0
                    ? maxDownloads.Value
                    : null,

                PasswordHash = !string.IsNullOrWhiteSpace(password)
                    ? BCrypt.Net.BCrypt.HashPassword(password)
                    : null
            };

            _db.Files.Add(record);
            await _db.SaveChangesAsync(cancellationToken);

            results.Add(MapToDto(record));
        }

        return Ok(results);
    }

    [HttpGet("{code}/info")]
    public async Task<ActionResult<FileResponseDto>> GetMetadata(string code)
    {
        var record = await _db.Files.FirstOrDefaultAsync(f => f.Code == code.ToUpper());
        if (record == null)
            return NotFound(new { message = "File not found." });

        if (IsExpiredOrLimitReached(record))
            return StatusCode(StatusCodes.Status410Gone, new { message = "The file has expired or has reached its download limit." });

        return Ok(MapToDto(record));
    }

    [HttpGet("{code}")]
    public async Task<IActionResult> DownloadGet(string code)
    {
        return await ProcessDownloadAsync(code, providedPassword: null);
    }

    [HttpPost("{code}")]
    public async Task<IActionResult> DownloadPost(string code, [FromBody] DownloadRequestDto? request)
    {
        return await ProcessDownloadAsync(code, request?.Password);
    }

    [HttpDelete("{code}")]
    public async Task<IActionResult> Delete(string code)
    {
        var normalizedCode = code.ToUpper();
        var record = await _db.Files.FirstOrDefaultAsync(f => f.Code == normalizedCode);
        if (record == null)
            return NotFound(new { message = "No file found to delete." });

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
                return NotFound(new { message = "File not found." });

            if (IsExpiredOrLimitReached(record))
                return StatusCode(StatusCodes.Status410Gone, new { message = "The file has expired or has reached its download limit." });

            if (!string.IsNullOrEmpty(record.PasswordHash))
            {
                if (string.IsNullOrEmpty(providedPassword) || !BCrypt.Net.BCrypt.Verify(providedPassword, record.PasswordHash))
                {
                    return Unauthorized(new { message = "The file is password protected. Please enter the correct password." });
                }
            }

            var stream = await _storage.GetFileStreamAsync(record.StoragePath);
            if (stream == null)
                return NotFound(new { message = "The physical file no longer exists on the server." });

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