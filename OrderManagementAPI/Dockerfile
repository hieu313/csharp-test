# Stage 1: build bằng SDK (image nặng)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY OrderManagementAPI.csproj .
# dotnet restore tương tự npm install/npm ci (nếu có lock file), nó sẽ tải các package về
RUN dotnet restore
COPY . .
# tương tự npm run build + gom ra một thư mục chỉ chứa những gì cần để chạy production
RUN dotnet publish -c Release -o /app/publish --no-restore

# Stage 2: chạy bằng runtime (image nhẹ, không có SDK)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
ENTRYPOINT ["dotnet", "OrderManagementAPI.dll"]
