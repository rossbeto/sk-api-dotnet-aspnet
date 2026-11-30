# syntax=docker/dockerfile:1
# Publish on the SDK image; run on the chiseled ASP.NET runtime (no shell, non-root, read-only root file system).
# The family's commands: serve (default) | migrate (EF Core migrations) | healthcheck.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/SkApiDotnetAspnet.Api/SkApiDotnetAspnet.Api.csproj src/SkApiDotnetAspnet.Api/
RUN --mount=type=cache,target=/root/.nuget/packages dotnet restore src/SkApiDotnetAspnet.Api/SkApiDotnetAspnet.Api.csproj
COPY src ./src
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/SkApiDotnetAspnet.Api/SkApiDotnetAspnet.Api.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
ARG VERSION=dev
LABEL org.opencontainers.image.title="sk-api-dotnet-aspnet" \
      org.opencontainers.image.description="sk-api-dotnet-aspnet: generated from the skeletons catalog" \
      org.opencontainers.image.version="${VERSION}"
WORKDIR /app
COPY --from=build /app ./
COPY config/*.env ./config/
ENV APP_ENV=prod VERSION=${VERSION} DOTNET_EnableDiagnostics=0
USER $APP_UID
EXPOSE 8000
HEALTHCHECK --interval=15s --timeout=3s --start-period=10s --retries=3 \
  CMD ["dotnet", "SkApiDotnetAspnet.Api.dll", "healthcheck"]
ENTRYPOINT ["dotnet", "SkApiDotnetAspnet.Api.dll"]
CMD ["serve"]
