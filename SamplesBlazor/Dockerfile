# TatukGIS Developer Kernel for ASP.NET Core - the Blazor sample in a Linux container.
#
# Build and run in this folder (the build context is the SamplesBlazor folder):
#   docker build -t dk-aspnet-samples-blazor .
#   docker run --rm -p 8080:8080 dk-aspnet-samples-blazor
# then open http://localhost:8080
#
# On Linux the maps are drawn with SkiaSharp. SamplesBlazor.csproj references SkiaSharp.NativeAssets.Linux and
# HarfBuzzSharp.NativeAssets.Linux. libSkiaSharp.so needs fontconfig, and the maps need at least one font
# family, so the runtime image adds libfontconfig1 and fonts-dejavu-core. Without them every map fails with
# "Renderer not registered". Add more font packages for other scripts or for the fonts your projects name.
#
# The application downloads the sample data at its first start and copies it to App_Data (see SampleData.cs), so a
# new container needs access to https://download.tatukgis.com. Data that is in App_Data when the image is built goes
# with the application. The application runs as the non-root user of the .NET images (app), which may write only
# App_Data and its home folder (the downloaded data is kept in /home/app/Documents/TatukGIS/Data).
# Each page of Interactive Server keeps a WebSocket connection, and the viewers of the maps live in the memory of
# the container: a proxy in front of it must pass WebSockets, and more than one container needs sticky sessions.
# Note: while SamplesBlazor.csproj references the local library build (the LOCAL-DK-TEST ItemGroup) instead of the
# TatukGIS.DK.ASPNETCore package (the NUGET-DK-TEST ItemGroup), this folder alone cannot be built. Then publish on Linux and copy the
# result into an image made from the "base" stage below.

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
RUN apt-get update \
 && apt-get install -y --no-install-recommends libfontconfig1 fonts-dejavu-core \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
RUN mkdir -p /app/App_Data && chown $APP_UID /app/App_Data
# the .NET images listen on port 8080
EXPOSE 8080
USER $APP_UID

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["SamplesBlazor.csproj", "./"]
RUN dotnet restore "SamplesBlazor.csproj"
COPY . .
# publish restores again: the restore above sees the project file only, and the SDK adds the package of the
# Blazor script (_framework/blazor.web.js) only to a project with .razor files
RUN dotnet publish "SamplesBlazor.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SamplesBlazor.dll"]
