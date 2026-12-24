# syntax=mirror.gcr.io/docker/dockerfile:1
# The frontend comes from Google's Docker Hub mirror: Docker Hub pulls fail from the hosted runners (#587).

# Build with the SDK named in global.json.
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:d50f6bd1a60bcc7a16eb0ea542e5663a7ddba5308a35f106c53e5c4465873831 AS build
WORKDIR /src
COPY .editorconfig global.json Directory.Build.props Directory.Packages.props ./
COPY src/Chalker.Domain/Chalker.Domain.csproj src/Chalker.Domain/
COPY src/Chalker.Web/Chalker.Web.csproj src/Chalker.Web/
RUN dotnet restore src/Chalker.Web/Chalker.Web.csproj
COPY src/ src/
COPY seed/ seed/
# Shown on the profile page. CI passes the version of the image; .git is not in the build context.
ARG APP_VERSION=0.0.0-dev
RUN dotnet publish src/Chalker.Web/Chalker.Web.csproj --configuration Release --no-restore --output /app -p:Version="${APP_VERSION}"

# Chiseled: no shell, no package manager, non-root by default; "extra" adds ICU and time-zone data (ADR 0011).
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra@sha256:62902a8f21a98ade71a906ba685357939da9c385528ca7b36a3708f04e676e7f
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
# The ports are set in code: 8080 for the application, 8081 for the health endpoints.
ENV ASPNETCORE_HTTP_PORTS=
EXPOSE 8080 8081
ENTRYPOINT ["dotnet", "Chalker.Web.dll"]
