using System.Text;
using FileSharing.Api.Controllers;
using FileSharing.Api.Data;
using FileSharing.Api.DTOs;
using FileSharing.Api.Models;
using FileSharing.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FileSharing.Tests;

public class FilesControllerTests
{
    // Tạo DbContext riêng biệt trên RAM cho từng test case để không bị lẫn dữ liệu
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new AppDbContext(options);
    }

    // Tạo file giả lập trong bộ nhớ (IFormFile)
    private static IFormFile CreateFakeFormFile(string fileName, string content, string contentType = "text/plain")
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, bytes.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    [Fact]
    public async Task Upload_ValidFile_ReturnsOkAndSavesMetadata()
    {
        // Arrange
        using var db = CreateInMemoryDbContext();
        var storage = new FakeStorageService();
        var controller = new FilesController(db, storage);
        var file = CreateFakeFormFile("bao-cao.txt", "Noi dung test");

        // Act
        var result = await controller.Upload(file, maxDownloads: 3, expiresInMinutes: 60);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FileResponseDto>(okResult.Value);
        Assert.Equal("bao-cao.txt", dto.OriginalFilename);
        Assert.Equal(6, dto.Code.Length);
        Assert.Equal(3, dto.MaxDownloads);
        Assert.Single(db.Files);
    }

    [Fact]
    public async Task Upload_EmptyFile_ReturnsBadRequest()
    {
        // Arrange
        using var db = CreateInMemoryDbContext();
        var storage = new FakeStorageService();
        var controller = new FilesController(db, storage);
        var emptyFile = CreateFakeFormFile("empty.txt", "");

        // Act
        var result = await controller.Upload(emptyFile, null, null);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Empty(db.Files);
    }

    [Fact]
    public async Task Download_ExceedsMaxDownloads_Returns410Gone()
    {
        // Arrange
        using var db = CreateInMemoryDbContext();
        var storage = new FakeStorageService();
        var controller = new FilesController(db, storage);

        var file = CreateFakeFormFile("once.txt", "Chi tai 1 lan");
        var uploadResult = await controller.Upload(file, maxDownloads: 1, expiresInMinutes: null);
        var dto = Assert.IsType<FileResponseDto>(Assert.IsType<OkObjectResult>(uploadResult.Result).Value);

        // Act 1: Tải lần 1 (hợp lệ)
        var firstDownload = await controller.Download(dto.Code);
        Assert.IsType<FileStreamResult>(firstDownload);

        // Act 2: Tải lần 2 (vượt giới hạn 1 lượt)
        var secondDownload = await controller.Download(dto.Code);

        // Assert
        var statusResult = Assert.IsType<ObjectResult>(secondDownload);
        Assert.Equal(StatusCodes.Status410Gone, statusResult.StatusCode);
    }

    [Fact]
    public async Task GetMetadata_ExpiredFile_Returns410Gone()
    {
        // Arrange: Tạo trực tiếp bản ghi đã hết hạn 5 phút trước
        using var db = CreateInMemoryDbContext();
        var storage = new FakeStorageService();
        db.Files.Add(new FileRecord
        {
            Code = "EXP123",
            OriginalFilename = "old.txt",
            MimeType = "text/plain",
            SizeBytes = 10,
            StoragePath = "old.txt",
            ExpiresAt = DateTime.UtcNow.AddMinutes(-5)
        });
        await db.SaveChangesAsync();

        var controller = new FilesController(db, storage);

        // Act
        var result = await controller.GetMetadata("EXP123");

        // Assert
        var statusResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status410Gone, statusResult.StatusCode);
    }

    [Fact]
    public async Task Delete_ExistingFile_RemovesFromDbAndStorage()
    {
        // Arrange
        using var db = CreateInMemoryDbContext();
        var storage = new FakeStorageService();
        var controller = new FilesController(db, storage);

        var file = CreateFakeFormFile("temp.txt", "Xoa file nay");
        var uploadResult = await controller.Upload(file, null, null);
        var dto = Assert.IsType<FileResponseDto>(Assert.IsType<OkObjectResult>(uploadResult.Result).Value);

        // Act
        var deleteResult = await controller.Delete(dto.Code);

        // Assert
        Assert.IsType<NoContentResult>(deleteResult);
        Assert.Empty(db.Files);
        Assert.Empty(storage.SavedFiles);
    }

    // Class giả lập IStorageService lưu file trên RAM để test chạy nhanh và sạch
    private class FakeStorageService : IStorageService
    {
        public Dictionary<string, byte[]> SavedFiles { get; } = new();

        public async Task<string> SaveFileAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, cancellationToken);
            var key = $"{Guid.NewGuid()}_{file.FileName}";
            SavedFiles[key] = ms.ToArray();
            return key;
        }

        public Task<Stream?> GetFileStreamAsync(string storagePath)
        {
            if (!SavedFiles.TryGetValue(storagePath, out var bytes))
                return Task.FromResult<Stream?>(null);

            Stream stream = new MemoryStream(bytes);
            return Task.FromResult<Stream?>(stream);
        }

        public void DeleteFile(string storagePath)
        {
            SavedFiles.Remove(storagePath);
        }
    }
}