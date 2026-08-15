FROM mcr.microsoft.com/dotnet/sdk:8.0@sha256:306301580fcaa5b445180e759db59309979002d1000669cb4cf58a567d0014bc AS build

WORKDIR /source

COPY src/Perpetuum.ExportedTypes/Perpetuum.ExportedTypes.csproj src/Perpetuum.ExportedTypes/
COPY src/Perpetuum/Perpetuum.csproj src/Perpetuum/
COPY src/Perpetuum.RequestHandlers/Perpetuum.RequestHandlers.csproj src/Perpetuum.RequestHandlers/
COPY src/Perpetuum.Bootstrapper/Perpetuum.Bootstrapper.csproj src/Perpetuum.Bootstrapper/
COPY src/Perpetuum.Server/Perpetuum.Server.csproj src/Perpetuum.Server/
COPY src/Perpetuum.PopulationProvisioner/Perpetuum.PopulationProvisioner.csproj src/Perpetuum.PopulationProvisioner/
COPY src/Perpetuum.Tests/Perpetuum.Tests.csproj src/Perpetuum.Tests/
RUN dotnet restore src/Perpetuum.Server/Perpetuum.Server.csproj \
    && dotnet restore src/Perpetuum.Tests/Perpetuum.Tests.csproj

COPY Directory.Build.targets ./
COPY src/ src/
RUN dotnet publish src/Perpetuum.Server/Perpetuum.Server.csproj \
    --configuration Release \
    --no-restore \
    --output /out \
    /p:SkipCodeGraph=true \
    /p:UseAppHost=false
RUN dotnet publish src/Perpetuum.PopulationProvisioner/Perpetuum.PopulationProvisioner.csproj \
    --configuration Release \
    --no-restore \
    --output /provisioner \
    /p:SkipCodeGraph=true \
    /p:UseAppHost=false

FROM build AS test

RUN dotnet test src/Perpetuum.Tests/Perpetuum.Tests.csproj \
    --configuration Release \
    --no-restore
RUN dotnet /out/Perpetuum.Server.dll --help

FROM mcr.microsoft.com/dotnet/runtime:8.0@sha256:a27922704a14d6d1ce103697aa3efa885902db33651b41a84ad1594fdf5be66e AS provisioner

WORKDIR /app
COPY --from=build /provisioner/ ./

ENV DOTNET_EnableDiagnostics=0
USER $APP_UID

ENTRYPOINT ["dotnet", "/app/Perpetuum.PopulationProvisioner.dll"]

FROM mcr.microsoft.com/dotnet/runtime:8.0@sha256:a27922704a14d6d1ce103697aa3efa885902db33651b41a84ad1594fdf5be66e

WORKDIR /app
COPY --from=build /out/ ./

ENV DOTNET_EnableDiagnostics=0
USER $APP_UID
EXPOSE 17700
STOPSIGNAL SIGTERM

ENTRYPOINT ["dotnet", "/app/Perpetuum.Server.dll"]
CMD ["/game"]
