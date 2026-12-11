# Giai đoạn 1: Build và Publish mã nguồn .NET 10
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy file csproj và khôi phục thư viện trước để tối ưu tốc độ build
COPY ["backend/FileSharing.Api/FileSharing.Api.csproj", "backend/FileSharing.Api/"]
RUN dotnet restore "backend/FileSharing.Api/FileSharing.Api.csproj"

# Copy toàn bộ mã nguồn backend và đóng gói bản Release
COPY backend/ backend/
WORKDIR "/src/backend/FileSharing.Api"
RUN dotnet publish "FileSharing.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Giai đoạn 2: Tạo môi trường chạy siêu nhẹ (Runtime)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Tạo sẵn thư mục lưu trữ file trong container
RUN mkdir -p /app/wwwroot/uploads /app/Uploads

# Tự động nhận cổng PORT do Render cấp phát (mặc định 8080 khi chạy trên máy)
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "dotnet FileSharing.Api.dll --urls http://0.0.0.0:${PORT:-8080}"]