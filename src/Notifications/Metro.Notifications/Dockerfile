# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Shared/Metro.Messaging.Contracts/Metro.Messaging.Contracts.csproj src/Shared/Metro.Messaging.Contracts/
COPY src/Notifications/Metro.Notifications/Metro.Notifications.csproj src/Notifications/Metro.Notifications/

RUN dotnet restore src/Notifications/Metro.Notifications/Metro.Notifications.csproj

COPY src/Shared/Metro.Messaging.Contracts/ src/Shared/Metro.Messaging.Contracts/
COPY src/Notifications/Metro.Notifications/ src/Notifications/Metro.Notifications/

RUN dotnet publish src/Notifications/Metro.Notifications/Metro.Notifications.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ARG APP_VERSION=local

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:8081
ENV ASPNETCORE_ENVIRONMENT=Production
ENV APP_VERSION=${APP_VERSION}

LABEL org.opencontainers.image.revision="${APP_VERSION}"

COPY --from=build /app/publish .

EXPOSE 8081

HEALTHCHECK --interval=10s --timeout=5s --start-period=30s --retries=5 \
    CMD curl -f http://127.0.0.1:8081/health || exit 1

ENTRYPOINT ["dotnet", "Metro.Notifications.dll"]
