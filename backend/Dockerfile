FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS base
WORKDIR /app
EXPOSE 8080

# 安裝必要的系統包，並清理快取以減少映像體積
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        wkhtmltopdf \
        xvfb \
        fonts-wqy-zenhei \
        fonts-wqy-microhei \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:8080

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# 僅複製後端專案，避免將整個工作區傳入建置脈絡
COPY ["backend/CodeUpdateAIBackEnd.csproj", "."]
RUN dotnet restore "CodeUpdateAIBackEnd.csproj"
COPY backend/. .

# 複製 MyDashboardApp 作為範本供系統使用
COPY MyDashboardApp ./MyDashboardAppTemplate

RUN dotnet publish "CodeUpdateAIBackEnd.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app

# 創建數據與範本目錄
RUN mkdir -p /app/data /app/templates

COPY --from=build /app/publish .
COPY --from=build /src/MyDashboardAppTemplate /app/templates/MyDashboardApp

ENTRYPOINT ["dotnet", "CodeUpdateAIBackEnd.dll"]
