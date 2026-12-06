FROM mcr.microsoft.com/dotnet/sdk:10.0.404@sha256:cf3f65c82e25016f002204a1940137934f5a368b4fa7084b6b744b08a4832eff AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/OpenGeoForge.Contracts/ src/OpenGeoForge.Contracts/
COPY src/GeoGateway.Api/ src/GeoGateway.Api/
RUN dotnet restore src/GeoGateway.Api/GeoGateway.Api.csproj
RUN dotnet publish src/GeoGateway.Api/GeoGateway.Api.csproj \
    --no-restore --configuration Release --output /app/publish -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15@sha256:446dbac5f41166b69462c29c109999b5bfc893993c4fe112cfe4a25e953272c5
WORKDIR /app
COPY --from=build /app/publish/ ./
USER app
ENTRYPOINT ["dotnet", "GeoGateway.Api.dll"]
