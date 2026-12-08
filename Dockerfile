# syntax=docker/dockerfile:1
# Build context = repository root (matches railway.toml: dockerfilePath ./InventoryAPI/Dockerfile)
#   docker build -f InventoryAPI/Dockerfile -t inventoryapi .

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first so the layer is cached until the csproj changes
COPY InventoryAPI/InventoryAPI/InventoryAPI.csproj InventoryAPI/InventoryAPI/
RUN dotnet restore InventoryAPI/InventoryAPI/InventoryAPI.csproj

COPY InventoryAPI/InventoryAPI/ InventoryAPI/InventoryAPI/
RUN dotnet publish InventoryAPI/InventoryAPI/InventoryAPI.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# curl is used by the container HEALTHCHECK
RUN apt-get update && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# Never run as root; uploads live on a mounted volume
RUN useradd --create-home --uid 10001 appuser \
    && mkdir -p /data/uploads /data/website-uploads \
    && chown -R appuser /data /app
USER appuser

COPY --from=build --chown=appuser /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    Uploads__RootPath=/data/uploads \
    Uploads__WebsiteProductsPath=/data/website-uploads

# Required at runtime (never baked into the image):
#   JWT_SECRET        (>= 32 chars)
#   MYSQL_CONNECTION  (or ConnectionStrings__DefaultConnection)
# Optional: Cors__AllowedOrigins__0=https://your-frontend, Database__AutoMigrate=true

EXPOSE 8080
VOLUME ["/data"]

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "InventoryAPI.dll"]
