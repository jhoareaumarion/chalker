# syntax=docker/dockerfile:1

# Build with the SDK named in global.json.
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:df45bb838cf806ad4436aac1bf2246187824dd6b87c7c6d08b35238a33a57112 AS build
WORKDIR /src
COPY .editorconfig global.json Directory.Build.props Directory.Packages.props ./
COPY src/Chalker.Domain/Chalker.Domain.csproj src/Chalker.Domain/
COPY src/Chalker.Web/Chalker.Web.csproj src/Chalker.Web/
RUN dotnet restore src/Chalker.Web/Chalker.Web.csproj
COPY src/ src/
COPY seed/ seed/
RUN dotnet publish src/Chalker.Web/Chalker.Web.csproj --configuration Release --no-restore --output /app

# Chiseled: no shell, no package manager, non-root by default; "extra" adds ICU and time-zone data (ADR 0011).
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra@sha256:7155f29d8f7a7e45497d1b47ff8ea880919f1a8879d02368cd63bec71ef8d5f0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
# The ports are set in code: 8080 for the application, 8081 for the health endpoints.
ENV ASPNETCORE_HTTP_PORTS=
EXPOSE 8080 8081
ENTRYPOINT ["dotnet", "Chalker.Web.dll"]
