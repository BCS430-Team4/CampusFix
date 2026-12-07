# ── Stage 1: Build frontend ──────────────────────────────────────────────────
FROM node:22-alpine AS frontend-build
WORKDIR /src/frontend

COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --ignore-scripts

COPY frontend/ ./
# Point the API proxy at the server container at build time (Vite only uses
# this during `vite dev`; for the static build we just need a placeholder so
# the config file parses correctly).
ENV CAMPUSFIX_API_URL=http://server:8080
RUN npx svelte-kit sync && npm run build

# ── Stage 2: Publish backend ─────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS server-build
WORKDIR /src

COPY CampusFix.Server/CampusFix.Server.csproj CampusFix.Server/
RUN dotnet restore CampusFix.Server/CampusFix.Server.csproj

COPY CampusFix.Server/ CampusFix.Server/
RUN dotnet publish CampusFix.Server/CampusFix.Server.csproj \
    -c Release \
    -o /app \
    --no-restore

# ── Stage 3: Runtime ─────────────────────────────────────────────────────────
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# Copy published server
COPY --from=server-build /app .

# Copy built frontend into wwwroot so UseFileServer() picks it up
COPY --from=frontend-build /src/frontend/dist ./wwwroot

# Prepare DataProtection key volume mount point for the non-root app user
RUN mkdir -p /app/.keys && chown -R "$APP_UID:$APP_UID" /app/.keys
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

EXPOSE 8080
ENTRYPOINT ["dotnet", "CampusFix.Server.dll"]
