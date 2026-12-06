# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["Lumivox.Shared/Lumivox.Shared.csproj", "Lumivox.Shared/"]
COPY ["Lumivox.Server/Lumivox.Server.csproj", "Lumivox.Server/"]
RUN dotnet restore "Lumivox.Server/Lumivox.Server.csproj"

COPY ["Lumivox.Shared/", "Lumivox.Shared/"]
COPY ["Lumivox.Server/", "Lumivox.Server/"]
WORKDIR /src/Lumivox.Server
RUN dotnet publish "Lumivox.Server.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Render mounts Persistent Disks (e.g. /var/data) owned by root, so ensure writable access
USER root
RUN mkdir -p /var/data/uploads /app/logs

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
EXPOSE 8080

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} dotnet Lumivox.Server.dll"]
