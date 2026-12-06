# Prepare stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS prepare

RUN apt update
RUN apt install curl -y

# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /project/

COPY --parents src/Contracts/**/*.csproj .
COPY --parents src/BuildingBlocks/**/*.csproj .
COPY --parents src/Services/Catalog/**/*.csproj .

RUN dotnet restore src/Services/Catalog/Api/

COPY --parents src/Contracts/ .
COPY --parents src/BuildingBlocks/ .
COPY --parents src/Services/Catalog/ .

RUN dotnet publish src/Services/Catalog/Api/ \
    -c Release \
    --no-restore \
    -o /project/publish 

# Runtime stage
FROM prepare AS runtime

WORKDIR /app

COPY --from=build /project/publish .

ENTRYPOINT [ "./Vendora.Services.Catalog.Api" ]