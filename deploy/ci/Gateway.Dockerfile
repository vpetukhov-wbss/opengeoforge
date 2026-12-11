FROM mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/OpenGeoForge.Contracts/ src/OpenGeoForge.Contracts/
COPY src/GeoGateway.Api/ src/GeoGateway.Api/
RUN dotnet restore src/GeoGateway.Api/GeoGateway.Api.csproj
RUN dotnet publish src/GeoGateway.Api/GeoGateway.Api.csproj \
    --no-restore --configuration Release --output /app/publish -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7
WORKDIR /app
COPY --from=build /app/publish/ ./
USER app
ENTRYPOINT ["dotnet", "GeoGateway.Api.dll"]
