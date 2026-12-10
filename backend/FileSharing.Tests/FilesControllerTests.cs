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
    private static AppDbContext CreateInMemoryDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        return new AppDbContext(options);
    }

    private static IFormFile CreateFakeFormFile(string fileName, byte[] bytes, string contentType = "text/plain")
    {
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
        using var db = CreateInMemoryDbContext();
        var controller = new FilesController(db, new FakeStorageService());
        var file = CreateFakeFormFile("bao-cao.txt", Encoding.UTF8.GetBytes("Noi dung hop le"));

        var result = await controller.Upload(file, maxDownloads: 3, expiresInMinutes: 60, password: null);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var dto = Assert.IsType<FileResponseDto>(okResult.Value);
        Assert.Equal("bao-cao.txt", dto.OriginalFilename);
        Assert.False(dto.HasPassword);
        Assert.Single(db.Files);
    }

    [Fact]
    public async Task Upload_SpoofedExeMagicBytes_ReturnsBadRequest()
    {
        using var db = CreateInMemoryDbContext();
        var controller = new FilesController(db, new FakeStorageService());

        // File giả mạo đuôi .pdf nhưng chứa Magic Bytes "MZ" (0x4D, 0x5A) của file .exe
        byte[] fakeExeBytes = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];
        var spoofedFile = CreateFakeFormFile("tailieu.pdf", fakeExeBytes, "application/pdf");

        var result = await controller.Upload(spoofedFile, null, null, null);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Empty(db.Files);
    }

    [Fact]
    public async Task Upload_FileLargerThan10MB_ReturnsBadRequest()
    {
        using var db = CreateInMemoryDbContext();
        var controller = new FilesController(db, new FakeStorageService());

        var oversizedBytes = new byte[10 * 1024 * 1024 + 1]; // 10MB + 1 byte
        var largeFile = CreateFakeFormFile("big.bin", oversizedBytes, "application/octet-stream");

        var result = await controller.Upload(largeFile, null, null, null);

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Download_PasswordProtectedFile_EnforcesPasswordVerification()
    {
        using var db = CreateInMemoryDbContext();
        var controller = new FilesController(db, new FakeStorageService());
        var file = CreateFakeFormFile("secret.txt", Encoding.UTF8.GetBytes("Tai lieu mat"));

        var uploadResult = await controller.Upload(file, null, null, password: "MatKhau123");
        var dto = Assert.IsType<FileResponseDto>(Assert.IsType<OkObjectResult>(uploadResult.Result).Value);
        Assert.True(dto.HasPassword);

        // 1. Tải bằng GET không kèm mật khẩu -> 401 Unauthorized
        var getResult = await controller.DownloadGet(dto.Code);
        Assert.IsType<UnauthorizedObjectResult>(getResult);

        // 2. Tải bằng POST với sai mật khẩu -> 401 Unauthorized
        var wrongPassResult = await controller.DownloadPost(dto.Code, new DownloadRequestDto { Password = "SaiMatKhau" });
        Assert.IsType<UnauthorizedObjectResult>(wrongPassResult);

        // 3. Tải bằng POST với đúng mật khẩu -> 200 FileStreamResult
        var rightPassResult = await controller.DownloadPost(dto.Code, new DownloadRequestDto { Password = "MatKhau123" });
        Assert.IsType<FileStreamResult>(rightPassResult);
    }

    [Fact]
    public async Task Download_ExceedsMaxDownloads_Returns410Gone()
    {
        using var db = CreateInMemoryDbContext();
        var controller = new FilesController(db, new FakeStorageService());
        var file = CreateFakeFormFile("once.txt", Encoding.UTF8.GetBytes("Chi tai 1 lan"));

        var uploadResult = await controller.Upload(file, maxDownloads: 1, expiresInMinutes: null, password: null);
        var dto = Assert.IsType<FileResponseDto>(Assert.IsType<OkObjectResult>(uploadResult.Result).Value);

        Assert.IsType<FileStreamResult>(await controller.DownloadGet(dto.Code));

        var secondDownload = await controller.DownloadGet(dto.Code);
        var statusResult = Assert.IsType<ObjectResult>(secondDownload);
        Assert.Equal(StatusCodes.Status410Gone, statusResult.StatusCode);
    }

    [Fact]
    public async Task Delete_ExistingFile_RemovesFromDbAndStorage()
    {
        using var db = CreateInMemoryDbContext();
        var storage = new FakeStorageService();
        var controller = new FilesController(db, storage);
        var file = CreateFakeFormFile("temp.txt", Encoding.UTF8.GetBytes("Xoa file"));

        var uploadResult = await controller.Upload(file, null, null, null);
        var dto = Assert.IsType<FileResponseDto>(Assert.IsType<OkObjectResult>(uploadResult.Result).Value);

        var deleteResult = await controller.Delete(dto.Code);

        Assert.IsType<NoContentResult>(deleteResult);
        Assert.Empty(db.Files);
        Assert.Empty(storage.SavedFiles);
    }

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

            return Task.FromResult<Stream?>(new MemoryStream(bytes));
        }

        public void DeleteFile(string storagePath) => SavedFiles.Remove(storagePath);
    }
}