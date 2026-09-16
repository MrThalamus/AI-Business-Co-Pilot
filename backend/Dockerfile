# Build and run the Dordam API as a container. Railway's service Root Directory must be set to
# `backend`, so every path below is relative to backend/, not to the repo root.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first, on their own layer: restore is the slow step, and it only needs to re-run
# when a dependency actually changes rather than on every source edit.
COPY Directory.Build.props ./
COPY src/Dordam.Domain/Dordam.Domain.csproj src/Dordam.Domain/
COPY src/Dordam.Application/Dordam.Application.csproj src/Dordam.Application/
COPY src/Dordam.Infrastructure/Dordam.Infrastructure.csproj src/Dordam.Infrastructure/
COPY src/Dordam.Api/Dordam.Api.csproj src/Dordam.Api/
RUN dotnet restore src/Dordam.Api/Dordam.Api.csproj

COPY src/ src/
RUN dotnet publish src/Dordam.Api/Dordam.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish


FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Only the published output crosses over — no SDK, no source, no NuGet cache.
COPY --from=build /app/publish ./

# Kept in step with the EXPOSE below and with Program.cs, which binds whatever PORT says. Railway
# overrides this with its own value; the default matters for `docker run` locally.
ENV PORT=8080
EXPOSE 8080

# The two paths that must survive a redeploy, pointed at a mount point rather than the container's
# own disk. See docs/setup/deployment.md — without a volume mounted at /data, every deploy
# invalidates the Data Protection key ring (making stored Page tokens undecryptable, forcing every
# seller to reconnect Facebook) and drops uploaded product images.
ENV DataProtection__KeyRingPath=/data/keys
ENV Storage__LocalRootPath=/data/uploads

ENTRYPOINT ["dotnet", "Dordam.Api.dll"]

#test comment