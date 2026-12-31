# TatukGIS Developer Kernel for ASP.NET Core - the samples in a Linux container.
#
# Build and run in this folder (the build context is the Samples folder):
#   docker build -t dk-aspnet-samples .
#   docker run --rm -p 8080:8080 dk-aspnet-samples
# then open http://localhost:8080
#
# On Linux the maps are drawn with SkiaSharp. Samples.csproj references SkiaSharp.NativeAssets.Linux and
# HarfBuzzSharp.NativeAssets.Linux. libSkiaSharp.so needs fontconfig, and the maps need at least one font
# family, so the runtime image adds libfontconfig1 and fonts-dejavu-core. Without them every map page shows
# "no renderer". Add more font packages for other scripts or for the fonts your projects name.
#
# The application downloads the sample data at its first start and copies it to App_Data (see SampleData.cs), so a
# new container needs access to https://download.tatukgis.com. Data that is in App_Data when the image is built goes
# with the application.
# Note: while Samples.csproj references the local library build (the LOCAL-DK-TEST ItemGroup) instead of the
# TatukGIS.DK.ASPNETCore package (the NUGET-DK-TEST ItemGroup), this folder alone cannot be built. Then publish on Linux and copy the
# result into an image made from the "base" stage below.

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
RUN apt-get update \
 && apt-get install -y --no-install-recommends libfontconfig1 fonts-dejavu-core \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
# the .NET 8 images listen on port 8080
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["Samples.csproj", "NuGet.Config", "./"]
RUN dotnet restore "Samples.csproj"
COPY . .
RUN dotnet publish "Samples.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Samples.dll"]
