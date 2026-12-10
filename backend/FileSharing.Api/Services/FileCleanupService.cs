using FileSharing.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace FileSharing.Api.Services;

public class FileCleanupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<FileCleanupService> _logger;
    private readonly TimeSpan _cleanupInterval = TimeSpan.FromMinutes(5); // Quét định kỳ mỗi 5 phút

    public FileCleanupService(IServiceScopeFactory scopeFactory, ILogger<FileCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("FileCleanupService đã khởi động. Chu kỳ quét: {Interval} phút.", _cleanupInterval.TotalMinutes);

        using var timer = new PeriodicTimer(_cleanupInterval);

        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await CleanupExpiredFilesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Có lỗi xảy ra trong quá trình dọn dẹp file hết hạn.");
            }
        }
    }

    private async Task CleanupExpiredFilesAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<IStorageService>();

        var now = DateTime.UtcNow;

        // Tìm tất cả file đã quá thời hạn HOẶC đã đạt giới hạn lượt tải
        var expiredFiles = await db.Files
            .Where(f => (f.ExpiresAt.HasValue && f.ExpiresAt.Value <= now) ||
                        (f.MaxDownloads.HasValue && f.DownloadCount >= f.MaxDownloads.Value))
            .ToListAsync(cancellationToken);

        if (expiredFiles.Count == 0)
            return;

        foreach (var file in expiredFiles)
        {
            storage.DeleteFile(file.StoragePath);
        }

        db.Files.RemoveRange(expiredFiles);
        await db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Đã dọn dẹp tự động {Count} file hết hạn/hết lượt tải lúc {Time}.", expiredFiles.Count, now);
    }
}