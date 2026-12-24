# Prepare stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS prepare

RUN apt update
RUN apt install curl -y

# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /project/

COPY src/Web/*.csproj src/Web/

# Only the .csproj is present here, so the SDK cannot see the .razor files and would skip
# the package that contains _framework/blazor.web.js. Request it explicitly.
RUN dotnet restore src/Web/ -p:RequiresAspNetWebAssets=true

COPY --parents src/Web/ .

RUN dotnet publish src/Web/ \
    -c Release \
    --no-restore \
    -o /project/publish/

# Runtime stage
FROM prepare AS runtime

WORKDIR /app/

COPY --from=build /project/publish/ .

ENTRYPOINT [ "./Vendora.Web" ]
