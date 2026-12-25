FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore only the .csproj first to maximize Docker layer caching.
COPY ImobiManager.Api.csproj ./
RUN dotnet restore ImobiManager.Api.csproj

COPY . ./
RUN dotnet publish ImobiManager.Api.csproj -c Release -o /app/publish --no-restore

# Debian-based image (not Alpine) for native library and font compatibility with QuestPDF.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl libfontconfig1 fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish ./

# Default directory for LocalDiskStorage (mount a persistent volume here in production).
RUN mkdir -p /app/data/storage && chown -R "$APP_UID:$APP_UID" /app/data

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:8080

EXPOSE 8080
USER $APP_UID

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl -fsS http://127.0.0.1:8080/health || exit 1

ENTRYPOINT ["dotnet", "ImobiManager.Api.dll"]
