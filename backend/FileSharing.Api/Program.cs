using FileSharing.Api.Data;
using FileSharing.Api.Services;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Dùng InMemory Database tạm thời trong lúc chưa có Supabase
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// Đăng ký dịch vụ lưu trữ file cục bộ
builder.Services.AddScoped<IStorageService, LocalStorageService>();

// Đăng ký worker chạy ngầm dọn file hết hạn
builder.Services.AddHostedService<FileCleanupService>();

// Cho phép Frontend gọi API (CORS)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(
                "http://localhost:3000", // Next.js / Create React App
                "http://localhost:5173"  // Vite (React / Vue)
            )
            .AllowAnyHeader()
            .AllowAnyMethod()
            // Quan trọng: Cho phép JS bên Frontend đọc header này để lấy đúng tên file gốc khi tải về
            .WithExposedHeaders("Content-Disposition");
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}


app.UseAuthorization();
app.UseCors("AllowFrontend");
app.MapControllers();

app.Run();