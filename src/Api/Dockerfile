# syntax=docker/dockerfile:1
# Build context: repository root (needs global.json and Directory.*.props).

FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble AS build
WORKDIR /src

COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Domain/Ledgerline.Domain.csproj src/Domain/packages.lock.json src/Domain/
COPY src/Application/Ledgerline.Application.csproj src/Application/packages.lock.json src/Application/
COPY src/Infrastructure/Ledgerline.Infrastructure.csproj src/Infrastructure/packages.lock.json src/Infrastructure/
COPY src/Api/Ledgerline.Api.csproj src/Api/packages.lock.json src/Api/
RUN dotnet restore src/Api/Ledgerline.Api.csproj --locked-mode

COPY src/ src/
RUN dotnet publish src/Api/Ledgerline.Api.csproj -c Release -o /app --no-restore -p:OpenApiGenerateDocuments=false

# Migration bundle: a single executable that applies pending migrations, run once by Compose
# before the API starts. The API itself never migrates the database.
FROM build AS migrations-build
COPY dotnet-tools.json ./
RUN dotnet tool restore \
 && dotnet ef migrations bundle --project src/Infrastructure --startup-project src/Infrastructure \
      --configuration Release --output /migrations/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra AS migrator
WORKDIR /migrations
COPY --from=migrations-build /migrations/efbundle .
# Reads LEDGERLINE_MIGRATIONS_CONNECTION through the design-time factory.
ENTRYPOINT ["./efbundle"]

# Chiseled-extra: no shell or package manager, non-root by default, ICU included for SqlClient.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble-chiseled-extra AS runtime
WORKDIR /app
COPY --from=build /app .
EXPOSE 8080
ENTRYPOINT ["dotnet", "Ledgerline.Api.dll"]
