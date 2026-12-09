using FileSharing.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FileSharing.Api.Data;

public class AppDbContext : DbContext
{
	public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

	public DbSet<FileRecord> Files => Set<FileRecord>();
}