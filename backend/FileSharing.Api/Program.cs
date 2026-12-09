using FileSharing.Api.Data;
using FileSharing.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Dùng InMemory Database tạm thời trong lúc chưa có Supabase
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseInMemoryDatabase("FileSharingTempDb"));

// Đăng ký dịch vụ lưu trữ file cục bộ
builder.Services.AddScoped<IStorageService, LocalStorageService>();

// Cho phép Frontend gọi API (CORS)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

app.Run();