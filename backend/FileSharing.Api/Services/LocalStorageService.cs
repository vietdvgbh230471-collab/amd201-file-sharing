namespace FileSharing.Api.Services;

public class LocalStorageService : IStorageService
{
	private readonly string _uploadFolder;

	public LocalStorageService(IWebHostEnvironment env)
	{
		_uploadFolder = Path.Combine(env.ContentRootPath, "Uploads");
		Directory.CreateDirectory(_uploadFolder);
	}

	public async Task<string> SaveFileAsync(IFormFile file, CancellationToken cancellationToken = default)
	{
		var uniqueFileName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
		var fullPath = Path.Combine(_uploadFolder, uniqueFileName);

		await using var stream = new FileStream(fullPath, FileMode.Create);
		await file.CopyToAsync(stream, cancellationToken);

		return uniqueFileName;
	}

	public Task<Stream?> GetFileStreamAsync(string storagePath)
	{
		var fullPath = Path.Combine(_uploadFolder, storagePath);
		if (!File.Exists(fullPath))
			return Task.FromResult<Stream?>(null);

		Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read);
		return Task.FromResult<Stream?>(stream);
	}

	public void DeleteFile(string storagePath)
	{
		var fullPath = Path.Combine(_uploadFolder, storagePath);
		if (File.Exists(fullPath))
			File.Delete(fullPath);
	}
}