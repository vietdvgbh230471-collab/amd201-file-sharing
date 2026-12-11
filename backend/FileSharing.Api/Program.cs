using FileSharing.Api.Data;
using FileSharing.Api.Services;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

<<<<<<< HEAD
// Kết nối PostgreSQL (Neon)
=======
>>>>>>> e4cf6db (chore: remove default WeatherForecast template files)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IStorageService, LocalStorageService>();

builder.Services.AddHostedService<FileCleanupService>();

<<<<<<< HEAD
// Cho phép Frontend (cả Localhost và tên miền deploy online) gọi API và đọc tên file gốc
=======
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});
>>>>>>> e4cf6db (chore: remove default WeatherForecast template files)

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
<<<<<<< HEAD
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod()

              .WithExposedHeaders("Content-Disposition");
=======
        policy.WithOrigins(
                "http://localhost:3000", 
                "http://localhost:5173" 
            )
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Content-Disposition");
>>>>>>> e4cf6db (chore: remove default WeatherForecast template files)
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

app.UseCors("AllowFrontend");
app.UseAuthorization();

app.MapControllers();

app.Run();