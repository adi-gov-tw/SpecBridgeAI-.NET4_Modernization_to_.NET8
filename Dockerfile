# syntax=docker/dockerfile:1

###############################
# Backend build/publish stages
###############################
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS backend-runtime
WORKDIR /app
EXPOSE 8080

# 安裝必要的系統套件（Chromium、中文字型等 - PuppeteerSharp 需要）
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        # Chromium 瀏覽器 (PuppeteerSharp 需要)
        chromium \
        # 中文字型
        fonts-wqy-zenhei \
        fonts-wqy-microhei \
        fonts-noto-cjk \
        # Chromium 依賴
        libx11-xcb1 \
        libxcomposite1 \
        libxcursor1 \
        libxdamage1 \
        libxi6 \
        libxtst6 \
        libnss3 \
        libcups2 \
        libxss1 \
        libxrandr2 \
        libasound2 \
        libatk1.0-0 \
        libatk-bridge2.0-0 \
        libpangocairo-1.0-0 \
        libgtk-3-0 \
        libgbm1 \
        libdrm2 \
        libxshmfence1 \
        # 其他工具
        ca-certificates \
    && rm -rf /var/lib/apt/lists/*

# 設定 Puppeteer 使用系統 Chromium
ENV PUPPETEER_EXECUTABLE_PATH=/usr/bin/chromium
ENV ASPNETCORE_URLS=http://+:8080

# ============================================
# 方案A: 使用本地已編譯的 publish 輸出
# ============================================
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS backend-with-local-build
WORKDIR /app
# 直接複製本地的 backend/publish-test 目錄(已經包含正確編譯的DLL)
COPY backend/publish-test /app/publish

# ============================================
# 方案B: Docker內部編譯 (保留作為備用)
# ============================================
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS backend-build
WORKDIR /src

# 僅複製專案檔，避免把整個工作區送進 Docker 層
COPY backend/CodeUpdateAIBackEnd.csproj ./
RUN dotnet restore "CodeUpdateAIBackEnd.csproj"

# 複製其餘程式碼與系統範本
COPY backend/. .
COPY MyDashboardApp ./MyDashboardAppTemplate

# 清理舊的編譯快取,強制完全重新編譯
RUN dotnet clean "CodeUpdateAIBackEnd.csproj" -c Release || true
RUN rm -rf /src/bin /src/obj || true

RUN dotnet publish "CodeUpdateAIBackEnd.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM backend-runtime AS backend-final
WORKDIR /app

# 建立資料與範本目錄
RUN mkdir -p /app/data /app/templates

COPY --from=backend-build /app/publish .
COPY --from=backend-build /src/MyDashboardAppTemplate /app/templates/MyDashboardApp

ENTRYPOINT ["dotnet", "CodeUpdateAIBackEnd.dll"]

################################
# Frontend build/runtime stages
################################
FROM node:18-alpine AS frontend-deps
RUN apk add --no-cache libc6-compat
WORKDIR /app

COPY frontend/package.json frontend/pnpm-lock.yaml* ./
# 🔐 安全性：使用固定版本的 pnpm 以避免依賴混淆攻擊
RUN \
  if [ -f pnpm-lock.yaml ]; then npm install -g pnpm@9.15.0 && pnpm install --no-frozen-lockfile; \
  else echo "pnpm-lock.yaml 不存在" && exit 1; \
  fi

FROM node:18-alpine AS frontend-builder
WORKDIR /app
COPY --from=frontend-deps /app/node_modules ./node_modules
COPY frontend/. .

# 設定建置期間需要的公開 API URL（可由 docker build --build-arg 傳入）
ARG NEXT_PUBLIC_API_BASE_URL
ENV NEXT_PUBLIC_API_BASE_URL=${NEXT_PUBLIC_API_BASE_URL}

# 安全性：使用固定版本的 pnpm 以避免依賴混淆攻擊
# 參考: https://pnpm.io/installation
RUN npm install -g pnpm@9.15.0 && pnpm run build

FROM node:18-alpine AS frontend-final
WORKDIR /app

ENV NODE_ENV=production
ARG NEXT_PUBLIC_API_BASE_URL
ENV NEXT_PUBLIC_API_BASE_URL=${NEXT_PUBLIC_API_BASE_URL}

RUN addgroup --system --gid 1001 nodejs \
    && adduser --system --uid 1001 nextjs

COPY --from=frontend-builder /app/public ./public
RUN mkdir .next && chown nextjs:nodejs .next
COPY --from=frontend-builder --chown=nextjs:nodejs /app/.next/standalone ./
COPY --from=frontend-builder --chown=nextjs:nodejs /app/.next/static ./.next/static

USER nextjs
EXPOSE 3000
ENV PORT=3000
ENV HOSTNAME=\"0.0.0.0\"
CMD ["node", "server.js"]

################################
# Unified runtime (one entrypoint)
################################
FROM backend-runtime AS fullstack-base
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl gnupg wget \
    && curl -fsSL https://deb.nodesource.com/setup_18.x | bash - \
    && apt-get install -y --no-install-recommends nodejs \
    && wget https://dot.net/v1/dotnet-install.sh -O dotnet-install.sh \
    && chmod +x dotnet-install.sh \
    && ./dotnet-install.sh --channel 9.0 --install-dir /usr/share/dotnet \
    && rm dotnet-install.sh \
    && rm -rf /var/lib/apt/lists/*

FROM fullstack-base AS fullstack-final
WORKDIR /app

COPY scripts/start-fullstack.sh /app/start-fullstack.sh
RUN chmod +x /app/start-fullstack.sh

RUN mkdir -p /app/data /app/templates /app/frontend/.next

# 使用本地編譯的DLL (方案A)
COPY --from=backend-with-local-build /app/publish /app/backend
# 如果要改用Docker內部編譯,改為: COPY --from=backend-build /app/publish /app/backend

# 複製模板資料夾 (從建置上下文根目錄)
COPY MyDashboardApp /app/templates/MyDashboardApp
COPY --from=frontend-builder /app/.next/standalone/ /app/frontend/
COPY --from=frontend-builder /app/.next/static /app/frontend/.next/static
COPY --from=frontend-builder /app/public /app/frontend/public

ENV ASPNETCORE_URLS=http://+:8080 \
    NODE_ENV=production \
    PORT=3000 \
    HOSTNAME=0.0.0.0

EXPOSE 8080 3000

ENTRYPOINT ["/app/start-fullstack.sh"]
