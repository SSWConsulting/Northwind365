# Runtime-only image: nothing is built here. Run infra/scripts/publish.sh first; it writes
# artifacts/publish/web (WebUI with the SPA and the marketing site) and artifacts/publish/migrations (MigrationService).
# Build context: the repository root (.dockerignore lets in only those two folders and the entrypoint).
# The base image sets ASPNETCORE_HTTP_PORTS=8080 and APP_UID (the non-root 'app' user).
FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY artifacts/publish/web/ /app/
COPY artifacts/publish/migrations/ /migrations/
COPY --chmod=0755 docker/entrypoint.sh /entrypoint.sh
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["/entrypoint.sh"]
