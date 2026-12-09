namespace FileSharing.Api.Services;

public interface IStorageService
{
    Task<string> SaveFileAsync(IFormFile file, CancellationToken cancellationToken = default);
    Task<Stream?> GetFileStreamAsync(string storagePath);
    void DeleteFile(string storagePath);
}