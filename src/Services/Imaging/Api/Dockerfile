# Prepare stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS prepare

RUN apt update
RUN apt install curl -y

# Model stage: 179 MB, Apache License 2.0. Downloaded once, then kept in the build cache.
FROM scratch AS model

ADD --checksum=sha256:60920e99c45464f2ba57bee2ad08c919a52bbf852739e96947fbb4358c0d964a \
    https://github.com/danielgatis/rembg/releases/download/v0.0.0/isnet-general-use.onnx /

# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /project/

COPY --parents src/BuildingBlocks/**/*.csproj .
COPY --parents src/Services/Imaging/**/*.csproj .

RUN dotnet restore src/Services/Imaging/Api/

COPY --parents src/BuildingBlocks/ .
COPY --parents src/Services/Imaging/ .

RUN dotnet publish src/Services/Imaging/Api/ \
    -c Release \
    --no-restore \
    -o /project/publish

# Runtime stage
FROM prepare AS runtime

WORKDIR /app

# Makes freed memory go back to the system at once. Without it, an image of 50 megapixels takes 1.9 GB
# instead of 1.4 GB, which is too close to the limit of 2 GB in Compose.
ENV MALLOC_MMAP_THRESHOLD_=1048576

COPY --from=model /isnet-general-use.onnx models/
COPY --from=build /project/publish .

ENTRYPOINT [ "./Vendora.Services.Imaging.Api" ]
